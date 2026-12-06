using System.ComponentModel.DataAnnotations;
using OrderFlow.Domain.Catalog;

namespace OrderFlow.Api.Features.Products;

public enum ProductSort
{
    Name = 0,
    PriceAsc = 1,
    PriceDesc = 2,
    Newest = 3,
}

/// <param name="Price">Philippine pesos, at most two decimals.</param>
public sealed record CreateProductRequest(
    [property: Required, StringLength(Product.SkuMaxLength)] string Sku,
    [property: Required, StringLength(Product.NameMaxLength)] string Name,
    [property: StringLength(Product.DescriptionMaxLength)] string? Description,
    [property: Required, StringLength(Product.CategoryMaxLength)] string Category,
    decimal Price,
    int StockOnHand);

public sealed record UpdateProductRequest(
    [property: Required, StringLength(Product.NameMaxLength)] string Name,
    [property: StringLength(Product.DescriptionMaxLength)] string? Description,
    [property: Required, StringLength(Product.CategoryMaxLength)] string Category,
    decimal Price,
    bool IsActive);

/// <param name="Delta">Units to add (delivery) or remove (damage, stock count). Stock cannot go below zero.</param>
public sealed record StockAdjustmentRequest(int Delta, [property: StringLength(200)] string? Reason);

public sealed record ProductResponse(
    Guid Id, string Sku, string Name, string? Description, string Category,
    decimal Price, string Currency, int StockOnHand, bool InStock, bool IsActive, DateTime UpdatedUtc)
{
    public const string Php = "PHP";

    public static ProductResponse From(Product p) =>
        new(p.Id, p.Sku, p.Name, p.Description, p.Category, p.Price, Php, p.StockOnHand, p.StockOnHand > 0, p.IsActive, p.UpdatedUtc);
}
