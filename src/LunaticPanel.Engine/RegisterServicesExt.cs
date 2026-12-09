global using Microsoft.Extensions.DependencyInjection;
using LunaticPanel.Core.Abstraction.Circuit;
using LunaticPanel.Core.Abstraction.Exceptions;
using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Messaging.Common;
using LunaticPanel.Core.Abstraction.Messaging.EngineBus;
using LunaticPanel.Core.Abstraction.Messaging.EventBus;
using LunaticPanel.Core.Abstraction.Messaging.EventScheduledBus;
using LunaticPanel.Core.Abstraction.Messaging.QuerySystem;
using LunaticPanel.Core.Abstraction.Plugin;
using LunaticPanel.Core.Abstraction.Tools;
using LunaticPanel.Core.Abstraction.Tools.EventScheduler;
using LunaticPanel.Core.Abstraction.Widgets;
using LunaticPanel.Core.Messaging;
using LunaticPanel.Core.Messaging.EngineBus;
using LunaticPanel.Core.Messaging.EventBus;
using LunaticPanel.Core.Messaging.EventScheduledBus;
using LunaticPanel.Core.Messaging.QuerySystem;
using LunaticPanel.Core.Utils;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.Engine.Bootstraper;
using LunaticPanel.Engine.Bootstraper.Engine;
using LunaticPanel.Engine.Infrastructure;
using LunaticPanel.Engine.Infrastructure.Implementations;
using LunaticPanel.Engine.Infrastructure.Interfaces;
using LunaticPanel.Engine.Layout;
using LunaticPanel.Engine.Layout.Menu;
using LunaticPanel.Engine.Mediator.Queries.Handlers;
using LunaticPanel.Engine.Pages.Dashboard;
using MaksimShimshon.Mediator;
using Microsoft.AspNetCore.Builder;
using MudBlazor;
using MudBlazor.Services;
using NuGet.Versioning;
using StatePulse.Net;
using System.Reflection;
namespace LunaticPanel.Engine;

public static class RegisterServicesExt
{
    private readonly static EngineBusRegistry _engineBusRegistry = new();
    private readonly static EventBusRegistry _eventBusRegistry = new();
    private readonly static EventScheduledBusRegistry _eventScheduledBusRegistry = new();
    private readonly static QueryBusRegistry _queryBusRegistry = new();
    private static NuGetVersion? _version;
    public static NuGetVersion Version
    {
        get
        {
            if (_version == default)
            {
                var panelVersion = typeof(IPlugin).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                _version = NuGetVersion.Parse(panelVersion!);
            }
            return _version;
        }
    }
    public static IBootstrap BuildBootstrap(this WebApplicationBuilder builder)
    {
        builder.Services.AddLunaticPanelServices();
        return new Bootstraper.Engine.Bootstraper(builder.Services, builder.Configuration);
    }

    public static void PrintStartupBanner(this WebApplicationBuilder builder)
    {
        Console.WriteLine("  ──────────────────────────────────────────────────────────────────────────────────────────────────".Cyan());
        Console.WriteLine("  ██╗     ██╗   ██╗███╗   ██╗ █████╗ ████████╗██╗ ██████╗██████╗  █████╗ ███╗   ██╗███████╗██╗     ".Yellow());
        Console.WriteLine("  ██║     ██║   ██║████╗  ██║██╔══██╗╚══██╔══╝██║██╔════╝██╔══██╗██╔══██╗████╗  ██║██╔════╝██║     ".Yellow());
        Console.WriteLine("  ██║     ██║   ██║██╔██╗ ██║██║  ██║   ██║   ██║██║     ██║  █╔╝██║  ██║██╔██╗ ██║█████╗  ██║     ".Yellow());
        Console.WriteLine("  ██║     ██║   ██║██╔═██╗██║███████║   ██║   ██║██║     ██████╔╝███████║██╔═██╗██║██═══╝  ██║     ".Yellow());
        Console.WriteLine("  ███████╗╚██████╔╝██║ ╚████║██║  ██║   ██║   ██║╚██████╗██║     ██║  ██║██║ ╚████║███████╗███████╗".Yellow());
        Console.WriteLine("  ╚══════╝ ╚═════╝ ╚═╝  ╚═══╝╚═╝  ╚═╝   ╚═╝   ╚═╝ ╚═════╝╚═╝     ╚═╝  ╚═╝╚═╝  ╚═══╝╚══════╝╚══════╝".Yellow() + "™".Magenta());
        Console.WriteLine($"  ──────────────────────────────────────────────────────────────────────────────────────────────────".Cyan());
        Console.WriteLine($"   Version {Version}  •  Maksim Shimshon © {DateTime.UtcNow.Year}  •  MIT License".Green());
        Console.WriteLine($"  ──────────────────────────────────────────────────────────────────────────────────────────────────".Cyan());
    }
    public static IServiceCollection AddLunaticPanelServices(this IServiceCollection services)
    {
        services.AddScoped<FetchMenuElementHandler>();
        services.AddScoped<FetchDashboardWidgetsHandler>();
        services.AddInfrastructureServices();
        services.AddCrazyReportUtilityService();
        services.AddLinuxCommandUtilityService();
        services.AddPluginLocationUtilityService("lunaticpanel");
        services.AddSafeFileWriterUtilityService();
        services.AddScoped<IPanelUpdateService, PanelUpdateService>();
        services.AddHttpClient();
        services.AddScoped<HostExceptionHandler>();
        services.AddScoped<MainMenuViewModel>();
        services.AddScoped<MainLayoutViewModel>();
        services.AddScoped<DashboardViewModel>();
        services.AddScoped<IBootstrapFileController, BootstrapFileController>();
        services.AddScoped<IWidgetComponentLifecycle, WidgetComponentLifecycle>();
        services.AddScoped<CircuitRegistry>();
        services.AddScoped<PanelControl>();
        services.AddStatePulseServices(o =>
        {
            o.DispatchEffectBehavior = StatePulse.Net.Configuration.DispatchEffectBehavior.Parallel;
            o.PulseTrackingPerformance = StatePulse.Net.Configuration.PulseTrackingModel.BlazorServerSafe;

            o.ScanAssemblies = [
                    typeof(RegisterServicesExt).Assembly,
                    typeof(Infrastructure.RegisterServicesExt).Assembly,
                ];
        });
        services.AddMediatorService();

        services.AddSingleton<IEngineBusRegistry>((sp) => _engineBusRegistry);
        services.AddSingleton<IEventBusRegistry>((sp) => _eventBusRegistry);
        services.AddSingleton<IQueryBusRegistry>((sp) => _queryBusRegistry);
        services.AddSingleton<IEventScheduledBusRegistry>((sp) => _eventScheduledBusRegistry);

        var toRegisterBusHandlers = BusScannerExt.ScanBusHandlers((busInfo) =>
        {
            if (busInfo.BusLifetime == EBusLifetime.Scoped)
                services.AddScoped(busInfo.HandlerType);
            else if (busInfo.BusLifetime == EBusLifetime.Transient)
                services.AddTransient(busInfo.HandlerType);
            else
                services.AddSingleton(busInfo.HandlerType);



            if (busInfo.BusType == EBusType.EventBus)
                _eventBusRegistry.Register(busInfo.Key, busInfo);
            else if (busInfo.BusType == EBusType.QueryBus)
                _queryBusRegistry.Register(busInfo.Key, busInfo);
            else if (busInfo.BusType == EBusType.EventScheduledBus)
                _eventScheduledBusRegistry.Register(busInfo.Key, busInfo);

            else
                _engineBusRegistry.Register(busInfo.Key, busInfo);

        }, typeof(RegisterServicesExt).Assembly);

        services.AddHostRedirectedServices();

        // Last, Esthablish Mediator Routing for every registered handler types.
        services.BuildMediatorRouting();
        return services;
    }

    /// <summary>
    /// This is also called by Bootstraper so ensure it follows a factory pattern or ensure full dependencies are included.
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public static IServiceCollection AddHostRedirectedServices(this IServiceCollection services)
    {
        services.AddInfrastructureRedirected();
        services.AddScoped<ICircuitRegistry>((sp) => sp.GetRequiredService<CircuitRegistry>());
        services.AddScoped<IPanelControl>((sp) => sp.GetRequiredService<PanelControl>());
        services.AddScoped<IHostControl>((sp) => sp.GetRequiredService<PanelControl>());
        services.AddScoped<IHostExceptionHandler>((sp) => sp.GetRequiredService<HostExceptionHandler>());

        services.AddMudServices(config =>
        {
            config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomCenter;
            config.SnackbarConfiguration.PreventDuplicates = false;
            config.SnackbarConfiguration.NewestOnTop = false;
            config.SnackbarConfiguration.ShowCloseIcon = true;
            config.SnackbarConfiguration.VisibleStateDuration = 10000;
            config.SnackbarConfiguration.HideTransitionDuration = 500;
            config.SnackbarConfiguration.ShowTransitionDuration = 500;
            config.SnackbarConfiguration.SnackbarVariant = Variant.Filled;
        });

        return services;
    }
    public static async Task RuntimeHostStartup(this IServiceProvider services)
    {

        var evtSchService = services.GetRequiredService<IEventScheduler>();
        var schEventRegistry = services.GetRequiredService<IEventScheduledBusRegistry>();
        foreach (var d in schEventRegistry.GetAllAvailable())
        {
            if (!d.Setting.ScheduleAtStartup) continue;
            var t = new EventScheduleObject(d.Key, d.Timing)
            {
                RunOnceOnly = d.Setting.RunOnlyOnce
            };

            evtSchService.Register(t, d.Setting.RunAtStartup);
        }

    }
    public static async Task RuntimeStartupBeforePluginsAsync(this IServiceProvider services)
    {
        await services.InfrastructureRuntimeBeforePlugins();
    }

    public static async Task RuntimeStartupAfterPluginsAsync(this IServiceProvider services)
    {
        await services.InfrastructureRuntimeAfterPlugins();

    }
}
