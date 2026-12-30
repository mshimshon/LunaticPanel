using LunaticPanel.Core.Abstraction.Mediator;
using LunaticPanel.Core.Abstraction.Mediator.Internals;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq.Expressions;
using System.Reflection;

namespace LunaticPanel.Core.Utils.Mediator;

internal sealed class MediatorEngine : IMediator
{
    internal static Dictionary<Type, Type> _requestCache = new();
    internal static Dictionary<Type, Func<object, object, CancellationToken, Task<object>>> _cacheResultMethod = new();
    internal static Dictionary<Type, Func<object, object, CancellationToken, Task>> _cacheNoResultMethod = new();

    private readonly IServiceProvider _serviceProvider;

    public MediatorEngine(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }


    public Task ExecuteAsync(IRequest request, CancellationToken ct = default)
    {
        var requestType = request.GetType();
        var handlerType = _requestCache[requestType];
        var handler = _serviceProvider.GetRequiredService(handlerType);
        var invoker = _cacheNoResultMethod[requestType];
        return invoker(handler, request, ct);
    }



    public async Task<TResult> ExecuteAsync<TResult>(IRequest<TResult> request, CancellationToken ct = default)
    {
        var requestType = request.GetType();
        var handlerType = _requestCache[requestType];
        var handler = _serviceProvider.GetRequiredService(handlerType);
        var invoker = _cacheResultMethod[requestType];
        var result = await invoker(handler, request, ct);
        return (TResult)result;
    }


    public static void BuildMediatorRouting(IServiceCollection services)
    {
        foreach (var sd in services)
        {
            var implType = sd.ImplementationType ?? sd.ImplementationInstance?.GetType() ?? sd.ServiceType;

            if (implType == null)
                continue;

            if (!typeof(MediatorCommonHandler).IsAssignableFrom(implType))
                continue;
            CrazyReportConsole.Report($"Found Mediator Handler: {implType.Name}");
            CacheMediatorService(implType);
        }
    }

    private static void CacheMediatorService(Type handlerType)
    {

        // Walk the type hierarchy: MediatorHandler<,> / MediatorHandler<> may be
        // base classes rather than interfaces.
        Type? current = handlerType;
        Type? genericIface = null;
        Type? nonGenericIface = null;

        while (current != null && current != typeof(object))
        {
            if (current.IsGenericType)
            {
                var def = current.GetGenericTypeDefinition();
                if (genericIface == null && def == typeof(MediatorHandler<,>))
                    genericIface = current;
                if (nonGenericIface == null && def == typeof(MediatorHandler<>))
                    nonGenericIface = current;
            }
            current = current.BaseType;
        }

        if (genericIface == null && nonGenericIface == null)
            throw new InvalidOperationException($"{handlerType} does not implement MediatorHandler<> or MediatorHandler<,>");

        Type requestType;
        Type closedHandlerType;

        if (genericIface != null)
        {
            // IRequestHandler<TRequest, TResult>
            var args = genericIface.GetGenericArguments();
            requestType = args[0];
            var resultType = args[1];

            closedHandlerType = typeof(MediatorHandler<,>)
                .MakeGenericType(requestType, resultType);
            _cacheResultMethod[requestType] = CreateResultDelegate(requestType, resultType, closedHandlerType)!;
        }
        else
        {
            // IRequestHandler<TRequest>
            var args = nonGenericIface!.GetGenericArguments();
            requestType = args[0];

            closedHandlerType = typeof(MediatorHandler<>)
                .MakeGenericType(requestType);
            _cacheNoResultMethod[requestType] = CreateNoResultDelegate(requestType, closedHandlerType);
        }
        Console.WriteLine($"Caching Mediator Handler: {requestType.Name} = {handlerType}");
        _requestCache[requestType] = handlerType;
    }

    public static Func<object, object, CancellationToken, Task<object>> CreateResultDelegate(Type requestType, Type resultType, Type genericInterfaceType)
    {
        // FIX: Look up method explicitly safely, bypassing issues with default arguments or empty lookups
        var methodName = nameof(MediatorHandler<,>.ExecAsync);
        var methodInfo = genericInterfaceType.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Could not locate {methodName} method on {genericInterfaceType.Name}");
        var handlerParam = Expression.Parameter(typeof(object), "handler");
        var requestParam = Expression.Parameter(typeof(object), "request");
        var ctParam = Expression.Parameter(typeof(CancellationToken), "ct");

        var castHandler = Expression.Convert(handlerParam, genericInterfaceType);
        var castRequest = Expression.Convert(requestParam, requestType);
        var methodCall = Expression.Call(castHandler, methodInfo, castRequest, ctParam);

        // Uses your containing extension/mediator class to extract the static converter
        var conversionMethod = typeof(MediatorEngine)
            .GetMethod(nameof(ConvertTaskToObject), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(resultType);

        var helperCall = Expression.Call(conversionMethod, methodCall);

        return Expression.Lambda<Func<object, object, CancellationToken, Task<object>>>(
            helperCall, handlerParam, requestParam, ctParam).Compile();
    }

    public static Func<object, object, CancellationToken, Task> CreateNoResultDelegate(Type requestType, Type nonGenericInterfaceType)
    {
        var methodName = nameof(MediatorHandler<>.ExecAsync);
        var methodInfo = nonGenericInterfaceType.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Could not locate {methodName} method on {nonGenericInterfaceType.Name}");

        var handlerParam = Expression.Parameter(typeof(object), "handler");
        var requestParam = Expression.Parameter(typeof(object), "request");
        var ctParam = Expression.Parameter(typeof(CancellationToken), "ct");

        var castHandler = Expression.Convert(handlerParam, nonGenericInterfaceType);
        var castRequest = Expression.Convert(requestParam, requestType);
        var methodCall = Expression.Call(castHandler, methodInfo, castRequest, ctParam);

        var castResult = Expression.Convert(methodCall, typeof(Task));

        return Expression.Lambda<Func<object, object, CancellationToken, Task>>(
            castResult, handlerParam, requestParam, ctParam).Compile();
    }

    private static async Task<object?> ConvertTaskToObject<T>(Task<T> task)
    {
        return await task;
    }
}
