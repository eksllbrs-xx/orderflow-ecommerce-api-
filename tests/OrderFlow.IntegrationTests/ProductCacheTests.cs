using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderFlow.Api.Data;
using OrderFlow.Api.Features.Products;
using OrderFlow.IntegrationTests.Infrastructure;

namespace OrderFlow.IntegrationTests;

/// <summary>ADR-005: product reads come from memory or Redis, and any product change invalidates them.</summary>
public sealed class ProductCacheTests(ContainersFixture containers) : IDisposable
{
    private readonly OrderFlowApiFactory _factory = new(containers);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<ProductResponse> GetProduct(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<ProductResponse>($"/api/products/{id}", TestApi.Json, Ct))!;

    [Fact]
    public async Task Repeated_reads_hit_the_database_once()
    {
        var product = await (await _factory.NewAdminAsync()).CreateProductAsync();
        var anyone = _factory.CreateClient();
        _factory.ProductQueries.Reset();

        for (var i = 0; i < 5; i++)
        {
            await GetProduct(anyone, product.Id);
            await anyone.ListProductsAsync();
        }

        Assert.Equal(1 + 2, _factory.ProductQueries.Count); // detail: 1 query; list page: COUNT + SELECT
    }

    [Fact]
    public async Task Fifty_simultaneous_cache_misses_cause_one_database_query()
    {
        var product = await (await _factory.NewAdminAsync()).CreateProductAsync();
        var anyone = _factory.CreateClient();
        _factory.ProductQueries.Reset();

        await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => GetProduct(anyone, product.Id)));

        Assert.Equal(1, _factory.ProductQueries.Count);
    }

    [Fact]
    public async Task Each_kind_of_product_write_is_visible_immediately()
    {
        var admin = await _factory.NewAdminAsync();
        var product = await admin.CreateProductAsync(name: "Mug", price: 300m, stock: 10);
        var anyone = _factory.CreateClient();
        await GetProduct(anyone, product.Id);   // cache the product
        await anyone.ListProductsAsync();      // and the list page

        // 1) Update details
        (await admin.PutAsJsonAsync($"/api/products/{product.Id}",
            new UpdateProductRequest("Mug", null, "Kitchen", 275m, IsActive: true), Ct)).EnsureSuccessStatusCode();
        Assert.Equal(275m, (await GetProduct(anyone, product.Id)).Price);
        Assert.Equal(275m, (await anyone.ListProductsAsync()).Items.Single().Price);

        // 2) Adjust stock
        (await admin.PostAsJsonAsync($"/api/products/{product.Id}/stock-adjustments", new StockAdjustmentRequest(-3, null), Ct))
            .EnsureSuccessStatusCode();
        Assert.Equal(7, (await GetProduct(anyone, product.Id)).StockOnHand);

        // 3) Create another product
        Assert.Single((await anyone.ListProductsAsync()).Items); // list page cached again
        var added = await admin.CreateProductAsync(name: "Plate");
        Assert.Contains((await anyone.ListProductsAsync()).Items, p => p.Id == added.Id);
    }

    [Fact]
    public async Task A_change_made_behind_the_apis_back_is_not_seen_until_the_cache_expires()
    {
        // Documents the trade-off: the cache is only invalidated by changes that go through the API.
        var product = await (await _factory.NewAdminAsync()).CreateProductAsync(name: "Mug");
        var anyone = _factory.CreateClient();
        await GetProduct(anyone, product.Id);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrderFlowDbContext>().Products
                .Where(p => p.Id == product.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, "Renamed in SQL"), Ct);
        }

        Assert.Equal("Mug", (await GetProduct(anyone, product.Id)).Name);
    }

    [Fact]
    public async Task A_second_api_instance_reads_from_redis_instead_of_mysql()
    {
        var product = await (await _factory.NewAdminAsync()).CreateProductAsync(name: "Shared mug");
        await GetProduct(_factory.CreateClient(), product.Id); // instance 1 loads it into memory and Redis

        // Instance 2: same database and same Redis prefix, but an empty in-memory cache.
        using var second = new OrderFlowApiFactory(containers, _factory.Settings);
        var fromSecond = await GetProduct(second.CreateClient(), product.Id);

        Assert.Equal("Shared mug", fromSecond.Name);
        Assert.Equal(0, second.ProductQueries.Count);
    }

    public void Dispose() => _factory.Dispose();
}
