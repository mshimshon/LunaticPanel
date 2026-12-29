using LunaticPanel.Core.Utils.Abstraction.Logging;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace LunaticPanel.Core.Abstraction.Mediator.Internals;

public abstract class MediatorCommonHandler
{
    protected ICrazyReport? _crazyReport;
    public MediatorCommonHandler(IServiceProvider serviceProvider)
    {
        _crazyReport = serviceProvider.GetService<ICrazyReport>();
        _crazyReport?.SetClass(GetType());
    }
    private Dictionary<Type, Func<object, Task>> _mappedExceptionHandlers = new();
    protected IReadOnlyDictionary<Type, Func<object, Task>> MappedExceptionHandlers => _mappedExceptionHandlers;
    protected void HandleExceptionWith<TException>(Func<TException, Task> onErrorFound) where TException : notnull, Exception
    {
        var type = typeof(TException);
        _mappedExceptionHandlers.TryAdd(type, (exception) => onErrorFound.Invoke((TException)exception));
    }
    protected bool MustThrow { get; private set; }
    protected void DoNotThrowExceptions() => MustThrow = false;
}

public abstract class MediatorCommonHandler<TRequest> : MediatorCommonHandler where TRequest : IRequest
{
    protected MediatorCommonHandler(IServiceProvider serviceProvider) : base(serviceProvider)
    {
    }

    public virtual Task ValidateAsync(TRequest data, CancellationToken ct = default) => Task.CompletedTask;
    public virtual Task OnAfterSuccessAsync(TRequest data, CancellationToken ct = default) => Task.CompletedTask;
    public virtual Task OnAfterFailureAsync(TRequest data, Exception ex, CancellationToken ct = default) => Task.CompletedTask;
}
