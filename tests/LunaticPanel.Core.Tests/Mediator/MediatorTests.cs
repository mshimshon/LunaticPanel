using LunaticPanel.Core.Abstraction.Mediator;
using LunaticPanel.Core.Utils.Mediator;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace LunaticPanel.Core.Tests.Mediator;

public class MediatorTests
{
    private static ServiceProvider BuildContainer()
    {
        var services = new ServiceCollection();

        // Mediator itself is transient
        services.AddTransient<IMediator, MediatorEngine>();

        // Handler registered as transient
        services.AddTransient<NoResultHandler>();
        services.AddTransient<ResultHandler>();
        services.AddScoped<HandlerFixture>();
        var provider = services.BuildServiceProvider();

        // Build the routing cache (handler registered as transient/scope)
        MediatorEngine.BuildMediatorRouting(services);

        return provider;
    }

    [Fact]
    public async Task ExecuteAsync_ShouldInvokeHandler()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        await mediator.ExecuteAsync(new NoResultRequest { Value = "ping" }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnResult()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        var result = await mediator.ExecuteAsync(new ResultRequest { Value = 21 }, TestContext.Current.CancellationToken);

        Assert.Equal(42, result);
    }


    [Fact]
    public void BuildMediatorRouting_ShouldCacheTransientHandlers()
    {
        var services = new ServiceCollection();
        services.AddTransient<NoResultHandler>();
        services.AddTransient<ResultHandler>();

        MediatorEngine.BuildMediatorRouting(services);

        Assert.True(MediatorEngine._requestCache.ContainsKey(typeof(NoResultRequest)));
        Assert.True(MediatorEngine._requestCache.ContainsKey(typeof(ResultRequest)));
        Assert.True(MediatorEngine._cacheNoResultMethod.ContainsKey(typeof(NoResultRequest)));
        Assert.True(MediatorEngine._cacheResultMethod.ContainsKey(typeof(ResultRequest)));
    }

    [Fact]
    public async Task Pipeline_ShouldRunValidate_Handle_AndAfterSuccess()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        var fixture = provider.GetRequiredService<HandlerFixture>();

        await mediator.ExecuteAsync(new NoResultRequest { Value = "pipeline" }, TestContext.Current.CancellationToken);

        Assert.Equal("pipeline", fixture.LastHandled);
        Assert.True(fixture.Validated);
        Assert.True(fixture.AfterSuccessCalled);
        Assert.False(fixture.AfterFailureCalled);
        Assert.Null(fixture.FailureException);
    }

    [Fact]
    public async Task Pipeline_ShouldHandleException()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        var fixture = provider.GetRequiredService<HandlerFixture>();
        await mediator.ExecuteAsync(new NoResultRequest { Value = null }, TestContext.Current.CancellationToken);
        Assert.True(fixture.NullExceptionHandled);
        Assert.False(fixture.AfterSuccessCalled);
        Assert.True(fixture.AfterFailureCalled);
    }

    [Fact]
    public async Task Pipeline_ShouldRethrowHandler()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        var fixture = provider.GetRequiredService<HandlerFixture>();

        await Assert.ThrowsAsync<ArgumentNullException>(() => mediator.ExecuteAsync(new ResultRequest { Value = default }, TestContext.Current.CancellationToken));

        Assert.True(fixture.Validated);
        Assert.True(fixture.NullExceptionHandled);
        Assert.True(fixture.AfterFailureCalled);
        Assert.False(fixture.AfterSuccessCalled);
    }

    [Fact]
    public async Task Pipeline_ShouldPassCancellationTokenToHandler()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        var fixture = provider.GetRequiredService<HandlerFixture>();

        using var cts = new CancellationTokenSource();

        await mediator.ExecuteAsync(new ResultRequest { Value = 5 }, cts.Token);

        Assert.False(cts.Token.IsCancellationRequested);
        Assert.True(fixture.Validated);
        Assert.True(fixture.AfterSuccessCalled);
    }

    [Fact]

    public async Task Pipeline_ShouldPropagateCancellation()
    {
        using var provider = BuildContainer();
        var mediator = provider.GetRequiredService<IMediator>();
        var fixture = provider.GetRequiredService<HandlerFixture>();


        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            mediator.ExecuteAsync(new NoResultRequest { Value = "cancelled" }, cts.Token));

        Assert.True(cts.Token.IsCancellationRequested);

    }
}
