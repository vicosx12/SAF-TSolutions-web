using Microsoft.AspNetCore.Mvc.Testing;
public sealed class SmokeTests:IClassFixture<WebApplicationFactory<Program>>
{
 readonly HttpClient client;public SmokeTests(WebApplicationFactory<Program> f)=>client=f.CreateClient();
 [Fact] public async Task Health_is_ok(){var r=await client.GetAsync("/health");r.EnsureSuccessStatusCode();}
}
