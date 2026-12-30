using LunaticPanel.Core.Abstraction.Exceptions;
using LunaticPanel.Core.Abstraction.Mediator.Internals;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualBasic;
using System;
using System.Diagnostics.CodeAnalysis;

namespace LunaticPanel.Core.Abstraction.Mediator;


public abstract class MediatorHandler<TRequest> : MediatorCommonHandler<TRequest> where TRequest : IRequest
{
    public MediatorHandler(IServiceProvider serviceProvider) : base(serviceProvider)
    {
    }


    internal async Task ExecAsync(TRequest data, CancellationToken ct = default)
    {
        Exception? foundError = default;
        try
        {
            ct.ThrowIfCancellationRequested();
            await ValidateAsync(data, ct);
            ct.ThrowIfCancellationRequested();
            await HandleAsync(data, ct);
        }
        catch (System.Exception ex)
        {
            foundError = ex;
            if (MappedExceptionHandlers.TryGetValue(ex.GetType(), out var handler))
                await handler.Invoke(ex);
            else
                FallbackException?.Invoke(ex);
            if (MustThrow)
                throw;
        }
        finally
        {
            ct.ThrowIfCancellationRequested();
            if (foundError != default)
                await OnAfterFailureAsync(data, foundError, ct);
            else
                await OnAfterSuccessAsync(data, ct);
        }

    }
    public abstract Task HandleAsync(TRequest data, CancellationToken ct = default);

}
public abstract class MediatorHandler<TRequest, TResponse> : MediatorCommonHandler<TRequest> where TRequest : IRequest<TResponse>
{
    public MediatorHandler(IServiceProvider serviceProvider) : base(serviceProvider)
    {
    }

    internal async Task<TResponse> ExecAsync(TRequest data, CancellationToken ct = default)
    {
        Exception? foundError = default;
        try
        {
            ct.ThrowIfCancellationRequested();
            await ValidateAsync(data, ct);
            ct.ThrowIfCancellationRequested();
            return await HandleAsync(data, ct);
        }
        catch (System.Exception ex)
        {
            foundError = ex;
            if (MappedExceptionHandlers.TryGetValue(ex.GetType(), out var handler))
                await handler.Invoke(ex);
            else
                FallbackException?.Invoke(ex);
            if (MustThrow)
                throw;
        }
        finally
        {
            ct.ThrowIfCancellationRequested();
            if (foundError != default)
                await OnAfterFailureAsync(data, foundError, ct);
            else
                await OnAfterSuccessAsync(data, ct);
        }
        return default!;
    }
    public abstract Task<TResponse> HandleAsync(TRequest data, CancellationToken ct = default);
}
