using System.Net;
using OrderFlow.IntegrationTests.Infrastructure;

namespace OrderFlow.IntegrationTests;

public sealed class ReadinessFailureTests(ContainersFixture containers)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Readiness_reports_unhealthy_when_redis_is_unreachable()
    {
        // Port 1 is never a Redis server. MySQL is real, so only the Redis check can fail.
        using var factory = new OrderFlowApiFactory(containers, new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = "127.0.0.1:1,connectTimeout=1000",
        });

        var response = await factory.CreateClient().GetAsync("/health/ready", Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_reports_unhealthy_when_mysql_is_unreachable()
    {
        using var factory = new OrderFlowApiFactory(containers, new Dictionary<string, string?>
        {
            ["ConnectionStrings:OrderFlowDb"] = "Server=127.0.0.1;Port=1;Database=none;User=none;Password=none;Connection Timeout=2",
            ["Database:MigrateOnStartup"] = "false",
            ["SeedAdmin:Email"] = null, // seeding needs the database
        });

        var response = await factory.CreateClient().GetAsync("/health/ready", Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
