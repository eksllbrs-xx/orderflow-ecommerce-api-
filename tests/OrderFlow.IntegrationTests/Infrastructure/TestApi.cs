using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using OrderFlow.Api.Features.Auth;
using OrderFlow.Api.Features.Products;
using OrderFlow.Api.Infrastructure;

namespace OrderFlow.IntegrationTests.Infrastructure;

/// <summary>Small helpers so tests read as user stories.</summary>
internal static class TestApi
{
    public const string DefaultPassword = "Correct-Horse-42";

    /// <summary>The API's JSON settings: web defaults plus enums as strings.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> RegisterAsync(this HttpClient client, string email, string password = DefaultPassword, string fullName = "Test Customer") =>
        client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, password, fullName), Ct);

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password = DefaultPassword) =>
        client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Ct);

    public static HttpClient WithBearer(this HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public static async Task<HttpClient> NewCustomerAsync(this OrderFlowApiFactory factory)
    {
        var client = factory.CreateClient();
        var email = $"customer-{Guid.NewGuid():N}@example.com";
        (await client.RegisterAsync(email)).EnsureSuccessStatusCode();
        var login = await client.LoginAsync(email);
        login.EnsureSuccessStatusCode();
        return client.WithBearer((await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!.AccessToken);
    }

    public static async Task<HttpClient> NewAdminAsync(this OrderFlowApiFactory factory)
    {
        var client = factory.CreateClient();
        var login = await client.LoginAsync(OrderFlowApiFactory.AdminEmail, OrderFlowApiFactory.AdminPassword);
        login.EnsureSuccessStatusCode();
        return client.WithBearer((await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!.AccessToken);
    }

    public static async Task<ProductResponse> CreateProductAsync(
        this HttpClient admin, string? sku = null, string name = "Coffee mug", string category = "Kitchen", decimal price = 349.50m, int stock = 10)
    {
        var response = await admin.PostAsJsonAsync("/api/products",
            new CreateProductRequest(sku ?? $"SKU-{Guid.NewGuid():N}"[..20], name, null, category, price, stock), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ProductResponse>(Json, Ct))!;
    }

    public static async Task<PagedResponse<ProductResponse>> ListProductsAsync(this HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<PagedResponse<ProductResponse>>($"/api/products{query}", Json, Ct))!;
}
