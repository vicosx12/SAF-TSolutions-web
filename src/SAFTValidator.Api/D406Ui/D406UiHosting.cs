using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using System.Net;
namespace SAFTValidator.Api.D406Ui;
public static class D406UiHosting
{
    public static IServiceCollection AddD406MudUi(this IServiceCollection services)
    {
        services.AddRazorComponents().AddInteractiveServerComponents();
        services.AddMudServices();
        services.AddScoped<D406ReadService>();
        services.AddScoped<D406DeclarationService>();
        return services;
    }
    public static WebApplication MapD406MudUi(this WebApplication app)
    {
        // Imported accounting data stays local-only; this is not production authorization.
        if (!app.Environment.IsDevelopment() && Environment.GetEnvironmentVariable("SAFT_D406_UI_ENABLED") != "true") return app;
        app.Use(async(context,next)=>{
            var path=context.Request.Path;
            if(path.StartsWithSegments("/d406")||path.StartsWithSegments("/_blazor")||path.StartsWithSegments("/api/d406-ui"))
            {
                var ip=context.Connection.RemoteIpAddress;
                if(ip is null || !IPAddress.IsLoopback(ip)){context.Response.StatusCode=403;return;}
            }
            await next(context);
        });
        app.UseAntiforgery();
        app.MapRazorComponents<D406App>().AddInteractiveServerRenderMode();
        app.MapGet("/api/d406-ui/{runId:guid}/{tab}",async Task<IResult> (Guid runId,string tab,int? skip,int? take,string? search,string? sort,bool? desc,long? parent,D406ReadService reader,CancellationToken ct)=>{
            try{
                var page=await reader.ReadAsync(new(runId,tab,skip??0,take??50,search??"",sort??"",desc??false,parent),ct);
                // Text values in JSON preserve decimal/BIGINT precision for diagnostic clients.
                return Results.Ok(new {page.Columns,page.Total,Rows=page.Rows.Select(r=>new {r.RunId,SourceOrdinal=r.SourceOrdinal?.ToString(),ParentOrdinal=r.ParentOrdinal?.ToString(),r.Identity,Cells=r.Cells.ToDictionary(x=>x.Key,x=>x.Value is null?null:CellText.Format(x.Value))})});
            }catch(ArgumentException){return Results.BadRequest(new{error="Invalid query"});}
        });
        return app;
    }
}
