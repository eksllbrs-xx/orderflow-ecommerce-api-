using System.Net;
using System.Net.Http.Json;
using OrderFlow.Api.Features.Products;
using OrderFlow.IntegrationTests.Infrastructure;

namespace OrderFlow.IntegrationTests;

public sealed class ProductTests(ContainersFixture containers) : IDisposable
{
    private readonly OrderFlowApiFactory _factory = new(containers);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admins_create_products_that_anyone_can_read()
    {
        var admin = await _factory.NewAdminAsync();

        var created = await admin.CreateProductAsync(sku: "mug-001", price: 349.50m, stock: 12);
        var read = await _factory.CreateClient().GetFromJsonAsync<ProductResponse>($"/api/products/{created.Id}", TestApi.Json, Ct);

        Assert.Equal("MUG-001", read!.Sku);
        Assert.Equal(349.50m, read.Price);
        Assert.Equal("PHP", read.Currency);
        Assert.Equal(12, read.StockOnHand);
        Assert.True(read.InStock);
    }

    [Fact]
    public async Task Customers_and_anonymous_users_cannot_change_the_catalog()
    {
        var customer = await _factory.NewCustomerAsync();
        var request = new CreateProductRequest("NOPE-1", "Nope", null, "Kitchen", 10m, 1);

        var asCustomer = await customer.PostAsJsonAsync("/api/products", request, Ct);
        var asAnonymous = await _factory.CreateClient().PostAsJsonAsync("/api/products", request, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, asCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, asAnonymous.StatusCode);
    }

    [Fact]
    public async Task Duplicate_skus_and_invalid_prices_are_rejected()
    {
        var admin = await _factory.NewAdminAsync();
        await admin.CreateProductAsync(sku: "DUP-001");

        var duplicate = await admin.PostAsJsonAsync("/api/products", new CreateProductRequest("dup-001", "Other", null, "Kitchen", 10m, 1), Ct);
        var badPrice = await admin.PostAsJsonAsync("/api/products", new CreateProductRequest("PRICE-1", "Cheap", null, "Kitchen", 9.999m, 1), Ct);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badPrice.StatusCode);
        Assert.Contains("price", await badPrice.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Listing_supports_search_category_sorting_and_paging()
    {
        var admin = await _factory.NewAdminAsync();
        await admin.CreateProductAsync(sku: "MUG-RED", name: "Red mug", category: "Kitchen", price: 300m);
        await admin.CreateProductAsync(sku: "MUG-BLUE", name: "Blue mug", category: "Kitchen", price: 250m);
        await admin.CreateProductAsync(sku: "TENT-2P", name: "Two-person tent", category: "Outdoor", price: 4500m);
        var anyone = _factory.CreateClient();

        var mugs = await anyone.ListProductsAsync("?search=mug&sort=PriceAsc");
        var bySkuPrefix = await anyone.ListProductsAsync("?search=tent");
        var outdoor = await anyone.ListProductsAsync("?category=outdoor");
        var secondPage = await anyone.ListProductsAsync("?pageSize=2&page=2");

        Assert.Equal(["Blue mug", "Red mug"], mugs.Items.Select(p => p.Name));
        Assert.Equal(["Two-person tent"], bySkuPrefix.Items.Select(p => p.Name));
        Assert.Equal(["Two-person tent"], outdoor.Items.Select(p => p.Name));
        Assert.Equal(3, secondPage.TotalCount);
        Assert.Equal(2, secondPage.TotalPages);
        Assert.Single(secondPage.Items);
    }

    [Fact]
    public async Task Deactivated_products_are_hidden_from_customers_but_visible_to_admins()
    {
        var admin = await _factory.NewAdminAsync();
        var product = await admin.CreateProductAsync(name: "Old mug");
        (await admin.PutAsJsonAsync($"/api/products/{product.Id}",
            new UpdateProductRequest("Old mug", null, "Kitchen", 100m, IsActive: false), Ct)).EnsureSuccessStatusCode();

        var publicGet = await _factory.CreateClient().GetAsync($"/api/products/{product.Id}", Ct);
        var publicList = await _factory.CreateClient().ListProductsAsync();
        var adminGet = await admin.GetAsync($"/api/products/{product.Id}", Ct);
        var adminList = await admin.ListProductsAsync("?includeInactive=true");

        Assert.Equal(HttpStatusCode.NotFound, publicGet.StatusCode);
        Assert.Empty(publicList.Items);
        Assert.Equal(HttpStatusCode.OK, adminGet.StatusCode);
        Assert.Single(adminList.Items);
    }

    [Fact]
    public async Task Stock_adjustments_cannot_take_stock_below_zero()
    {
        var admin = await _factory.NewAdminAsync();
        var product = await admin.CreateProductAsync(stock: 5);
        var url = $"/api/products/{product.Id}/stock-adjustments";

        var delivery = await admin.PostAsJsonAsync(url, new StockAdjustmentRequest(10, "Delivery"), Ct);
        var tooMuch = await admin.PostAsJsonAsync(url, new StockAdjustmentRequest(-16, "Write-off"), Ct);
        var writeOff = await admin.PostAsJsonAsync(url, new StockAdjustmentRequest(-15, "Write-off"), Ct);

        Assert.Equal(15, (await delivery.Content.ReadFromJsonAsync<ProductResponse>(TestApi.Json, Ct))!.StockOnHand);
        Assert.Equal(HttpStatusCode.Conflict, tooMuch.StatusCode);
        var empty = (await writeOff.Content.ReadFromJsonAsync<ProductResponse>(TestApi.Json, Ct))!;
        Assert.Equal(0, empty.StockOnHand);
        Assert.False(empty.InStock);
    }

    [Fact]
    public async Task Concurrent_stock_adjustments_are_never_lost()
    {
        var admin = await _factory.NewAdminAsync();
        var product = await admin.CreateProductAsync(stock: 0);

        // 20 deliveries of +5 at the same moment. A read-modify-write would lose some of them.
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            admin.PostAsJsonAsync($"/api/products/{product.Id}/stock-adjustments", new StockAdjustmentRequest(5, null), Ct)));

        var after = await admin.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}", TestApi.Json, Ct);
        Assert.Equal(100, after!.StockOnHand);
    }

    public void Dispose() => _factory.Dispose();
}
