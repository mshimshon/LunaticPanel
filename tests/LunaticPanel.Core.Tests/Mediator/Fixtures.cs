using LunaticPanel.Core.Abstraction.Mediator;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LunaticPanel.Core.Tests.Mediator;

public class NoResultRequest : IRequest
{
    public string Value { get; set; } = string.Empty;
}

public class ResultRequest : IRequest<int>
{
    public int Value { get; set; }
}

/// <summary>
/// Shared fixture injected via DI so tests can track and validate handler
/// invocations without direct access to the (transient) handler instances.
/// </summary>
public class HandlerFixture
{
    public string? LastHandled { get; set; }
    public bool NullExceptionHandled { get; set; }
    public bool UnhandledExceptionHandled { get; set; }
    public bool CancellationRequested { get; set; }
    public bool Validated { get; set; }
    public bool AfterSuccessCalled { get; set; }
    public bool AfterFailureCalled { get; set; }
    public Exception? FailureException { get; set; }

    public void Reset()
    {
        LastHandled = null;
        CancellationRequested = false;
        Validated = false;
        AfterSuccessCalled = false;
        AfterFailureCalled = false;
        FailureException = null;
    }
}

public class NoResultHandler : MediatorHandler<NoResultRequest>
{
    private readonly HandlerFixture _fixture;

    public NoResultHandler(IServiceProvider serviceProvider, HandlerFixture fixture) : base(serviceProvider)
    {
        _fixture = fixture;
        HandleExceptionWith<ArgumentNullException>(NullException);
        FallbackExceptionWith(UnhandledException);
        DoNotThrowExceptions();
    }
    private Task NullException(ArgumentNullException ex)
    {
        _fixture.NullExceptionHandled = true;
        return Task.CompletedTask;
    }
    private Task UnhandledException(Exception ex)
    {
        _fixture.UnhandledExceptionHandled = true;
        return Task.CompletedTask;
    }
    public override Task HandleAsync(NoResultRequest data, CancellationToken ct = default)
    {
        if (data.Value is null)
            throw new ArgumentNullException();
        _fixture.LastHandled = data.Value;
        _fixture.CancellationRequested = ct.IsCancellationRequested;
        return Task.CompletedTask;
    }

    public override Task ValidateAsync(NoResultRequest data, CancellationToken ct = default)
    {
        _fixture.Validated = true;
        return Task.CompletedTask;
    }

    public override Task OnAfterSuccessAsync(NoResultRequest data, CancellationToken ct = default)
    {
        _fixture.AfterSuccessCalled = true;
        return Task.CompletedTask;
    }

    public override Task OnAfterFailureAsync(NoResultRequest data, Exception ex, CancellationToken ct = default)
    {
        _fixture.AfterFailureCalled = true;
        _fixture.FailureException = ex;
        return Task.CompletedTask;
    }
}

public class ResultHandler : MediatorHandler<ResultRequest, int>
{
    private readonly HandlerFixture _fixture;

    public ResultHandler(IServiceProvider serviceProvider, HandlerFixture fixture) : base(serviceProvider)
    {
        _fixture = fixture;
        HandleExceptionWith<ArgumentNullException>(NullException);
        FallbackExceptionWith(UnhandledException);
    }
    private Task NullException(ArgumentNullException ex)
    {
        _fixture.NullExceptionHandled = true;
        return Task.CompletedTask;
    }
    private Task UnhandledException(Exception ex)
    {
        _fixture.UnhandledExceptionHandled = true;
        return Task.CompletedTask;
    }

    public override Task<int> HandleAsync(ResultRequest data, CancellationToken ct = default)
    {
        if (data.Value == default)
            throw new ArgumentNullException();
        _fixture.CancellationRequested = ct.IsCancellationRequested;
        return Task.FromResult(data.Value * 2);
    }

    public override Task ValidateAsync(ResultRequest data, CancellationToken ct = default)
    {
        _fixture.Validated = true;
        return Task.CompletedTask;
    }

    public override Task OnAfterSuccessAsync(ResultRequest data, CancellationToken ct = default)
    {
        _fixture.AfterSuccessCalled = true;
        return Task.CompletedTask;
    }

    public override Task OnAfterFailureAsync(ResultRequest data, Exception ex, CancellationToken ct = default)
    {
        _fixture.AfterFailureCalled = true;
        _fixture.FailureException = ex;
        return Task.CompletedTask;
    }
}
