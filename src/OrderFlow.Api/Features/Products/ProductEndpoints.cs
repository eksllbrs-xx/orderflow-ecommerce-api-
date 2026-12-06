using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Api.Data;
using OrderFlow.Api.Infrastructure;
using OrderFlow.Api.Infrastructure.Auth;
using OrderFlow.Domain.Catalog;

namespace OrderFlow.Api.Features.Products;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        group.MapGet("/", List).WithSummary("Active products with search, category filter, sorting and paging (cached)");
        group.MapGet("/{id:guid}", Get).WithSummary("One product (cached)");

        var admin = group.MapGroup("/").RequireAuthorization(AuthServiceCollectionExtensions.AdminOnlyPolicy);
        admin.MapPost("/", Create).WithSummary("Create a product (admin)");
        admin.MapPut("/{id:guid}", Update).WithSummary("Update or deactivate a product (admin)");
        admin.MapPost("/{id:guid}/stock-adjustments", AdjustStock).WithSummary("Add or remove stock (admin)");
        return app;
    }

    private static async Task<PagedResponse<ProductResponse>> List(
        ClaimsPrincipal user,
        OrderFlowDbContext db,
        ProductCache cache,
        CancellationToken ct,
        [StringLength(100)] string? search = null,
        [StringLength(Product.CategoryMaxLength)] string? category = null,
        ProductSort sort = ProductSort.Name,
        [Range(1, 10_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20,
        bool includeInactive = false)
    {
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();

        // Admin view with inactive products: always fresh from the database, never cached.
        if (includeInactive && user.IsAdmin())
        {
            return await QueryPageAsync(db, search, category, sort, page, pageSize, activeOnly: false, ct);
        }

        var key = string.Create(CultureInfo.InvariantCulture,
            $"products:list:{search?.ToUpperInvariant()}|{category?.ToUpperInvariant()}|{sort}|{page}|{pageSize}");
        return await cache.GetOrLoadAsync(key,
            async token => await QueryPageAsync(db, search, category, sort, page, pageSize, activeOnly: true, token), ct);
    }

    private static async Task<Results<Ok<ProductResponse>, NotFound>> Get(
        Guid id, ClaimsPrincipal user, OrderFlowDbContext db, ProductCache cache, CancellationToken ct)
    {
        var product = await cache.GetOrLoadAsync($"products:{id}", async token =>
        {
            var entity = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, token);
            return entity is null ? null : ProductResponse.From(entity);
        }, ct);

        return product is null || (!product.IsActive && !user.IsAdmin())
            ? TypedResults.NotFound()
            : TypedResults.Ok(product);
    }

    private static async Task<Results<Created<ProductResponse>, ProblemHttpResult>> Create(
        CreateProductRequest request, OrderFlowDbContext db, ProductCache cache, TimeProvider time, CancellationToken ct)
    {
        var product = new Product(request.Sku, request.Name, request.Description, request.Category,
            request.Price, request.StockOnHand, time.GetUtcNow().UtcDateTime); // invalid input → 400
        db.Products.Add(product);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict,
                title: "SKU already exists", detail: $"Another product already uses SKU {product.Sku}.");
        }

        await cache.InvalidateAsync(ct);
        return TypedResults.Created($"/api/products/{product.Id}", ProductResponse.From(product));
    }

    private static async Task<Results<Ok<ProductResponse>, NotFound>> Update(
        Guid id, UpdateProductRequest request, OrderFlowDbContext db, ProductCache cache, TimeProvider time, CancellationToken ct)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return TypedResults.NotFound();
        }

        product.Update(request.Name, request.Description, request.Category, request.Price, request.IsActive, time.GetUtcNow().UtcDateTime);

        // EF writes only the changed columns, so this never overwrites StockOnHand
        // that a checkout may have changed in the meantime.
        await db.SaveChangesAsync(ct);
        await cache.InvalidateAsync(ct);
        return TypedResults.Ok(ProductResponse.From(product));
    }

    private static async Task<Results<Ok<ProductResponse>, NotFound, ProblemHttpResult>> AdjustStock(
        Guid id, StockAdjustmentRequest request, OrderFlowDbContext db, ProductCache cache, TimeProvider time, CancellationToken ct)
    {
        Product.ValidateStockAdjustment(request.Delta); // → 400
        var now = time.GetUtcNow().UtcDateTime;

        // One atomic statement (ADR-002): no lost updates when checkouts change stock at the same time.
        var updated = await db.Products
            .Where(p => p.Id == id && p.StockOnHand + request.Delta >= 0 && p.StockOnHand + request.Delta <= Product.MaxStock)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.StockOnHand, p => p.StockOnHand + request.Delta)
                .SetProperty(p => p.UpdatedUtc, now), ct);

        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return TypedResults.NotFound();
        }

        if (updated == 0)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Stock out of range",
                detail: $"Cannot adjust by {request.Delta}: {product.StockOnHand} units on hand, and stock must stay between 0 and {Product.MaxStock:N0}.");
        }

        await cache.InvalidateAsync(ct);
        return TypedResults.Ok(ProductResponse.From(product));
    }

    private static async Task<PagedResponse<ProductResponse>> QueryPageAsync(
        OrderFlowDbContext db, string? search, string? category, ProductSort sort, int page, int pageSize, bool activeOnly, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking();
        if (activeOnly)
        {
            query = query.Where(p => p.IsActive);
        }

        if (search is not null)
        {
            var sku = Product.NormalizeSku(search);
            query = query.Where(p => p.Name.Contains(search) || p.Sku.StartsWith(sku));
        }

        if (category is not null)
        {
            query = query.Where(p => p.Category == category); // MySQL's default collation compares case-insensitively
        }

        query = sort switch
        {
            ProductSort.PriceAsc => query.OrderBy(p => p.Price).ThenBy(p => p.Id),
            ProductSort.PriceDesc => query.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            ProductSort.Newest => query.OrderByDescending(p => p.CreatedUtc).ThenBy(p => p.Id),
            _ => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
        };

        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResponse<ProductResponse>([.. items.Select(ProductResponse.From)], page, pageSize, total);
    }
}
