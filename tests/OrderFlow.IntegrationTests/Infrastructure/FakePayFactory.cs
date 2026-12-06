extern alias fakepay;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OrderFlow.IntegrationTests.Infrastructure;

/// <summary>Boots the FakePay gateway simulator in memory.</summary>
public sealed class FakePayFactory : WebApplicationFactory<fakepay::OrderFlow.FakePay.FakePayEntryPoint>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");
}
