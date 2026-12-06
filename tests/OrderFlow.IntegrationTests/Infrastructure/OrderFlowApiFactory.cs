using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace OrderFlow.IntegrationTests.Infrastructure;

/// <summary>Boots the real OrderFlow.Api in memory against its own fresh MySQL database and the shared Redis.</summary>
public sealed class OrderFlowApiFactory(ContainersFixture containers, IReadOnlyDictionary<string, string?>? settings = null)
    : WebApplicationFactory<Program>
{
    /// <summary>Starts at the real current time; tests move it forward to simulate expiry.</summary>
    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:OrderFlowDb", containers.NewDatabaseConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", containers.RedisConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });
    }
}
