using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace GlowBook.IntegrationTests;

public sealed class HealthEndpointTests : IClassFixture<HealthEndpointTests.TestApplicationFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(TestApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetHealthReturnsHealthyStatus()
    {
        var response = await _client.GetAsync("/health");
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("Healthy", body.Status);
    }

    [Fact]
    public async Task GetCurrentUserWithoutTokenReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetProfessionalBusinessWithoutTokenReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/v1/professional/business");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/bookings")]
    [InlineData("/api/v1/professional/bookings")]
    [InlineData("/api/v1/admin/users")]
    [InlineData("/api/v1/admin/audit-logs")]
    [InlineData("/api/v1/me/data")]
    public async Task Protected_resources_without_token_return_unauthorized(string path)
    {
        var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("traceId", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task StudioBookingPreflightAllowsTheCurrentGlowOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/professional/bookings");
        request.Headers.Add("Origin", "https://glow.lunamaygroup.co.za");
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("https://glow.lunamaygroup.co.za", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Contains("authorization", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")), StringComparison.OrdinalIgnoreCase);
    }

    private sealed record HealthResponse(string Status);

    public sealed class TestApplicationFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", "test-only-signing-key-at-least-thirty-two-bytes");
            builder.UseSetting("ConnectionStrings:GlowBook", "Host=localhost;Database=glowbook_test;Username=test");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:GlowBook"] = "Host=localhost;Database=glowbook_test;Username=test",
                    ["Jwt:Issuer"] = "GlowBook.Tests",
                    ["Jwt:Audience"] = "GlowBook.Tests",
                    ["Jwt:SigningKey"] = "test-only-signing-key-at-least-thirty-two-bytes"
                }));
        }
    }
}
