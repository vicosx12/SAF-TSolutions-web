using Microsoft.AspNetCore.Mvc.Testing;

public sealed class SmokeTests :
    IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient client;

    public SmokeTests(
        WebApplicationFactory<Program> factory)
    {
        client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_is_ok()
    {
        var ct =
            TestContext.Current.CancellationToken;

        using var response =
            await client.GetAsync(
                "/health",
                ct);

        response.EnsureSuccessStatusCode();
    }
}
