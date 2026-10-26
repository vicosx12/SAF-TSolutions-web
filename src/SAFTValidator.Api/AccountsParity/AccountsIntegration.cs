using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
namespace SAFTValidator.Api.AccountsParity;
public static class AccountsIntegration
{
    public static IServiceCollection AddAccountsParity(this IServiceCollection services, bool configureHost = true)
    {
        services.AddScoped<AccountsService>();
        if(configureHost) { services.AddRazorComponents().AddInteractiveServerComponents(); services.AddMudServices(); }
        return services;
    }
    public static void MapAccountsParity(this WebApplication app)
    {
        app.MapGet("/api/d406/imports/{runId:guid}/accounts-parity",async
            (Guid runId,AccountsService service,CancellationToken ct)=> {
                try { return Results.Ok(await service.ReadAsync(runId,new AccountsFilter(),ct)); }
                catch(KeyNotFoundException e) { return Results.NotFound(new{error=e.Message}); }
                catch(InvalidOperationException e) { return Results.Conflict(new{error=e.Message}); }
            });
    }
}
