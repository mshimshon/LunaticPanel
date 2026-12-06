using LunaticPanel.Core.Abstraction.Plugin;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.Engine;
using LunaticPanel.Engine.Bootstraper;
using LunaticPanel.Engine.Bootstraper.Engine;
using MudBlazor;
using System.Diagnostics;
using System.Reflection;
using App = LunaticPanel.Hybrid.Web.App;
var builder = WebApplication.CreateBuilder(args);
builder.PrintStartupBanner();
bool waitForDebugger = args.Contains("--debugger", StringComparer.OrdinalIgnoreCase) || bool.TryParse(Environment.GetEnvironmentVariable("LP_WAIT_FOR_DEBUGGER"), out var wait) && wait;
if (waitForDebugger)
{
    if (!Debugger.IsAttached)
    {
        Console.WriteLine($"Waiting for debugger to attach... Process ID: {Environment.ProcessId}");
        while (!Debugger.IsAttached)
            Thread.Sleep(100); // Check every 100ms
    }
    _ = Task.Run(() =>
    {
        while (Debugger.IsAttached)
            Thread.Sleep(50);
        System.Console.WriteLine("Quit Debugger is Detached");
        Environment.Exit(0);
    });


}

builder.Services.AddRazorComponents().AddInteractiveServerComponents().AddCircuitOptions(o => o.DetailedErrors = true);
builder.WebHost.UseKestrel();
builder.Services.AddHttpContextAccessor();

IBootstrap boostraper = builder.BuildBootstrap();
WebApplication app = builder.Build();

await boostraper.SetupAsync(app, app.Services);
app.UseStaticFiles();
app.MapStaticAssets();
await boostraper.RunAsync(app.Services);

// await Bootstrap.BootstrapRunAsync(app, app.Services, app.Configuration);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseRouting();            // REQUIRED
app.UseAntiforgery();

app.UseStatusCodePagesWithRedirects("/errors/{0}");
app.MapRazorComponents<App>()
.AddInteractiveServerRenderMode()
.AddAdditionalAssemblies([.. boostraper.AdditionalAssemblies]);





app.Lifetime.ApplicationStarted.Register(() =>
{
    var sources = app.Services.GetServices<EndpointDataSource>();

    foreach (var source in sources)
    {
        Console.WriteLine($"SOURCE: {source.GetType().FullName}");

        foreach (var endpoint in source.Endpoints)
        {
            //Console.WriteLine($"  ENDPOINT TYPE : {endpoint.GetType().FullName}");
            //Console.WriteLine($"  DISPLAY NAME  : {endpoint.DisplayName}");
            bool isComponentRoute = endpoint.Metadata
            .Any(p => string.Equals(p.GetType().FullName, "Microsoft.AspNetCore.Components.Endpoints.ComponentTypeMetadata", StringComparison.OrdinalIgnoreCase));
            if (!isComponentRoute) continue;
            if (endpoint is RouteEndpoint routeEndpoint)
            {
                Console.WriteLine($"  ROUTE         : {routeEndpoint.RoutePattern.RawText}");
            }

            Console.WriteLine();
        }
    }
});


await app.RunAsync();
