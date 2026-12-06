using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace OrderFlow.Api.Infrastructure;

public static class RedisSetup
{
    /// <summary>
    /// One shared Redis connection, used as the second level of <c>HybridCache</c> (ADR-005).
    /// The app still starts if Redis is down; readiness reports it, and the cache falls back to memory.
    /// </summary>
    public static IServiceCollection AddOrderFlowCaching(
        this IServiceCollection services, string redisConnectionString, IConfiguration configuration)
    {
        services.AddOptions<CacheOptions>()
            .BindConfiguration(CacheOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<ProductCache>();

        var options = ConfigurationOptions.Parse(redisConnectionString);
        options.AbortOnConnectFail = false;
        var connection = new Lazy<Task<IConnectionMultiplexer>>(
            async () => await ConnectionMultiplexer.ConnectAsync(options));

        services.AddSingleton(connection);
        services.AddStackExchangeRedisCache(o =>
        {
            o.InstanceName = configuration[$"{CacheOptions.SectionName}:{nameof(CacheOptions.InstanceName)}"] ?? "orderflow:";
            o.ConnectionMultiplexerFactory = () => connection.Value;
        });
        services.AddHybridCache();
        return services;
    }

    /// <summary>Readiness check: Redis answers PING.</summary>
    internal sealed class RedisHealthCheck(Lazy<Task<IConnectionMultiplexer>> connection) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            try
            {
                var redis = await connection.Value;
                var latency = await redis.GetDatabase().PingAsync();
                return HealthCheckResult.Healthy($"PING {latency.TotalMilliseconds:0.#} ms");
            }
            catch (RedisException ex)
            {
                return HealthCheckResult.Unhealthy("Redis is unreachable", ex);
            }
        }
    }
}
