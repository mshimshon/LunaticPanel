using LunaticPanel.Core.Abstraction.Mediator;
using LunaticPanel.Core.Abstraction.Plugin;
using LunaticPanel.Core.Utils.Abstraction.FileWatcher;
using LunaticPanel.Core.Utils.Abstraction.FileWatcher.Enums;
using LunaticPanel.Core.Utils.Abstraction.IO;
using LunaticPanel.Core.Utils.Abstraction.LinuxCommand;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.Core.Utils.FileWatcher;
using LunaticPanel.Core.Utils.IO;
using LunaticPanel.Core.Utils.LinuxCommand;
using LunaticPanel.Core.Utils.Logging;
using LunaticPanel.Core.Utils.Mediator;
using LunaticPanel.Core.Utils.Plugin;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text;

namespace LunaticPanel.Core.Utils;

public static class RegisterUtilitiesExt
{
    public static void AddUtilityServices(this IServiceCollection services, string assemblyName)
    {
        services.AddLinuxCommandUtilityService();
        services.AddPluginLocationUtilityService(assemblyName);
        services.AddCrazyReportUtilityService();
        services.AddSafeFileWriterUtilityService();
        services.AddSafeFileWriterUtilityService();
        services.AddFileWatcherFactoryUtilityService();
        services.AddScoped<IMediator, MediatorEngine>();
    }

    /// <summary>
    /// Should be Called after adding all services.
    /// </summary>
    public static void RouteMediatorHandlers(this IServiceCollection services)
    {
        MediatorEngine.BuildMediatorRouting(services);
    }

    public static void AddLinuxCommandUtilityService(this IServiceCollection services)
    {
        services.AddScoped<ILinuxCommand, LinuxCommandRunner>();
        services.AddCrazyReportUtilityService();
    }
    public static void AddPluginLocationUtilityService(this IServiceCollection services, string assemblyName)
    {
        //TODO: REGISTER ALL INDIVIDUALLY INCLUDE USER
        services.AddTransient<IPluginLocation>((sp) => new PluginLocation(assemblyName));
        services.AddScoped<IPluginSystemLocation>((sp) => new PluginLocation(assemblyName));
        services.AddScoped<IPluginWebLocation>((sp) => new PluginLocation(assemblyName));
        // IPluginSystemLocation
    }

    public static void AddCrazyReportUtilityService(this IServiceCollection services)
    {
        services.AddTransient(typeof(ICrazyReport<>), typeof(CrazyReport<>));
        services.AddTransient<ICrazyReport, CrazyReport>();
    }

    public static void AddSafeFileWriterUtilityService(this IServiceCollection services)
    {
        services.AddScoped<IAtomicFileSystem, AtomicFileSystem>();
    }
    public static void AddFileWatcherFactoryUtilityService(this IServiceCollection services)
    {
        services.AddScoped<IFileWatcherSystemFactory, FileWatcherSystemFactory>();
    }

    public static void AddFileWatcherFor<TAction>(this IServiceCollection services, string path, string filePattern, FileWatchEvent[] whatToWatch, Func<TAction, IServiceProvider, Task> onNotify)
where TAction : IFileWatcherAction
    {
        services.AddScoped<IFileWatcherSystem<TAction>>((sp) => new FileWatcherSystem<TAction>(path, filePattern, whatToWatch, onNotify, sp));
    }

    public static void AddSingletonFileWatcherFor<TAction>(this IServiceCollection services, string path, string filePattern, FileWatchEvent[] whatToWatch, Func<TAction, IServiceProvider, Task> onNotify)
    where TAction : IFileWatcherAction
    {
        services.AddSingleton<IFileWatcherSystem<TAction>>((sp) => new FileWatcherSystem<TAction>(path, filePattern, whatToWatch, onNotify, sp));
    }

    public static IFileWatcherSystem<TAction> StartFileWatcherFor<TAction>(this IServiceProvider sp)
        where TAction : IFileWatcherAction => sp.GetRequiredService<IFileWatcherSystem<TAction>>();
}
