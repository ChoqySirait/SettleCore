using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SettleCore.IntegrationTests;

public class HealthEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetHealth_Should_Return_Ok_And_Healthy_Payload()
    {
        HttpResponseMessage response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        JsonElement payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", payload.GetProperty("status").GetString());
        Assert.Equal("SettleCore.Api", payload.GetProperty("service").GetString());
        Assert.True(payload.TryGetProperty("timestampUtc", out JsonElement timestamp));
        Assert.False(string.IsNullOrWhiteSpace(timestamp.GetString()));
    }
}
