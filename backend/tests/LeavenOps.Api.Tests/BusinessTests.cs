using System.Net.Http.Json;
using LeavenOps.Api.Modules.Business;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class BusinessTests(ApiFactory factory)
{
    [Fact]
    public async Task Business_name_comes_from_configuration_and_is_public()
    {
        await using var configured = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["Business:Name"] = "  Panadería Centro " })));

        var business = await configured.CreateClient().GetFromJsonAsync<BusinessResponse>("/api/business");

        Assert.Equal(new BusinessResponse("Panadería Centro", "America/Monterrey", "MXN"), business);
    }

    [Fact]
    public async Task Without_a_business_name_the_product_name_is_used()
    {
        await using var unnamed = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["Business:Name"] = "" })));

        var business = await unnamed.CreateClient().GetFromJsonAsync<BusinessResponse>("/api/business");

        Assert.Equal(BusinessController.DefaultName, business!.Name);
    }
}
