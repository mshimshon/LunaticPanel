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
    /// <summary>
    /// Fallback delegate invoked when an exception is raised that has no mapped handler.
    /// </summary>
    protected Func<object, Task>? FallbackException { get; private set; }
    /// <summary>
    /// Read-only view of the exception type to handler mappings registered via <see cref="HandleExceptionWith{TException}(Func{TException, Task})"/>.
    /// </summary>
    protected IReadOnlyDictionary<Type, Func<object, Task>> MappedExceptionHandlers => _mappedExceptionHandlers;
    /// <summary>
    /// Maps a specific exception type to a dedicated handler. The first registration for a given exception type wins; subsequent registrations are ignored.
    /// </summary>
    /// <typeparam name="TException">The exception type to handle.</typeparam>
    /// <param name="onErrorFound">The handler invoked when an exception of type <typeparamref name="TException"/> is raised.</param>
    protected void HandleExceptionWith<TException>(Func<TException, Task> onErrorFound) where TException : notnull, Exception
    {
        var type = typeof(TException);
        _mappedExceptionHandlers.TryAdd(type, (exception) => onErrorFound.Invoke((TException)exception));
    }
    /// <summary>
    /// Registers a fallback delegate that is invoked when an unexpected exception is raised and no mapped handler matches it.
    /// </summary>
    /// <typeparam name="TException">The exception type the fallback handler expects.</typeparam>
    /// <param name="onErrorFound">The fallback handler invoked for unmatched exceptions.</param>
    protected void FallbackExceptionWith<TException>(Func<TException, Task> onErrorFound) where TException : notnull, Exception
    {
        var type = typeof(TException);
        FallbackException = (exception) => onErrorFound.Invoke((TException)exception);
    }
    /// <summary>
    /// Indicates whether exceptions should be re-thrown after being handled.
    /// </summary>
    protected bool MustThrow { get; private set; } = true;
    /// <summary>
    /// Disables re-throwing of exceptions after they have been handled.
    /// </summary>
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
