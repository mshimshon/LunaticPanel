using LunaticPanel.Package.Server.Application.Exceptions;
using LunaticPanel.Package.Server.Application.Mediator.Commands;
using LunaticPanel.Package.Server.Application.Mediator.Commands.Exceptions;
using LunaticPanel.Package.Server.Application.Mediator.Queries;
using LunaticPanel.Package.Server.Application.Payloads;
using LunaticPanel.Package.Server.Application.Payloads.Requests;
using LunaticPanel.Package.Server.Domain.Exceptions;
using LunaticPanel.Package.Server.Infrastructure;
using LunaticPanel.Package.Server.Infrastructure.Exceptions;
using LunaticPanel.Package.Server.Web.Payloads;
using LunaticPanel.Package.Server.Web.Payloads.Enums;
using MaksimShimshon.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using NuGet.Versioning;
using System.Net;

namespace LunaticPanel.Package.Server.Web;

public static class ServiceRegistrationExt
{
    internal static void AddWebLayerServices(this WebApplicationBuilder app)
    {
        app.Services.AddInfrastructureLayerServices();
    }

    internal static HashSet<string> _aPIs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);


    private static void AddEndpointsVersion1(this WebApplication app)
    {

        var version = "v1";
        if (_aPIs.Contains(version)) return;
        _aPIs.Add(version);
        var v1Group = app.MapGroup($"/lpkg/{version}");
        v1Group.MapGet("/package/push", ([FromBody] ManifestPayload data, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new GetUploadAccessQuery(data)));

        v1Group.MapPost("/package/push/{uploadId:regex(^[a-zA-Z0-9-]+$)}", ([FromRoute] string uploadId, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new PackageUploadCommand(uploadId)));

        v1Group.MapPost("/package/create", ([FromBody] ManifestPayload data, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new CreateManifestCommand(data)));
        v1Group.MapPost("/package/validate", ([FromBody] PackageValidationRequest data, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new PackageValidationCommand(data)));
        v1Group.MapPost("/package/hide/{id}/{version}", ([FromRoute] string id, [FromRoute] string version, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new HideManifestVersionCommand(id, version)));
        v1Group.MapPost("/package/endlife", ([FromBody] EndOfLifeRequest data, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new EndManifestLifeCommand(data)));
        v1Group.MapPost("/package/search", ([FromBody] ManifestSearchRequest data, IMediator mediator)
            => mediator.ExecuteAsync(new SearchManifestQuery(data)));
        v1Group.MapGet("/package/info/{id}", ([FromRoute] string id, [FromServices] IMediator mediator) =>
            mediator.ExecuteAsync(new GetAllPackageVersionsQuery(id)));
        v1Group.MapGet("/package/info/{id}/{version}", ([FromRoute] string id, [FromRoute] string version, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new GetSpecificPackageVersionQuery(id, version)));
        v1Group.MapGet("/package/latest/{id}", ([FromRoute] string id, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new GetLatestPackageQuery(id)));
        v1Group.MapGet("/package/panel/{panelVersion}/latest/{id}", ([FromRoute] string panelVersion, [FromRoute] string id, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new GetLatestPackageQuery(id, panelVersion)));
        v1Group.MapGet("/package/download/{id}/{version}", ([FromRoute] string id, [FromRoute] string version, [FromServices] IMediator mediator)
            => mediator.ExecuteAsync(new GetPackageDownloadTargetQuery(id, version)));
    }
    internal static void AddEndpoints(this WebApplication app)
    {
        app.AddEndpointsVersion1();
        app.MapGet("/lpkg/versions", () => _aPIs);
    }


    public static Dictionary<Type, Func<object, CodedExceptionPayload>> customException = new();
    public static Dictionary<Type, Func<object, CodedExceptionPayload>> internalException = new();
    internal static void UseExceptionHandlerFor<TException>(this WebApplication app, Func<TException, CodedExceptionPayload> onErrorFound)
        where TException : Exception
    {
        Type exceptionType = typeof(TException);
        if (customException.ContainsKey(exceptionType))
            return;

        customException[exceptionType] = (e) =>
        {
            return onErrorFound.Invoke((TException)e);
        };

    }

    private static void InternalExceptionHandlerFor<TException>(this WebApplication app, Func<TException, CodedExceptionPayload> onErrorFound)
        where TException : Exception
    {
        Type exceptionType = typeof(TException);
        if (internalException.ContainsKey(exceptionType))
            return;

        internalException[exceptionType] = (e) =>
        {
            return onErrorFound.Invoke((TException)e);
        };

    }
    private static bool _exceptionHandlingEnable = false;
    private static void HandleSelfExceptions(this WebApplication app)
    {
        app.InternalExceptionHandlerFor<PackageValidationException>(a => new CodedExceptionPayload(a.Code, a.Message, a.ValidationResult, ExceptionProvenencePayload.Application));
        app.InternalExceptionHandlerFor<DomainCodedException>(a => new CodedExceptionPayload(a.Code, a.Message, ExceptionProvenencePayload.Domain));
        app.InternalExceptionHandlerFor<AppLayerException>(a => new CodedExceptionPayload(a.Code, a.Message, ExceptionProvenencePayload.Application));
        app.InternalExceptionHandlerFor<InfrastructureCodedException>(a => new CodedExceptionPayload(a.Code, a.Message, ExceptionProvenencePayload.Application));
    }

    private static CodedExceptionPayload GenerateCodedException(Exception ex)
    {
        var exType = ex.GetType();
        var testList = customException;
        foreach (var kv in customException)
        {
            var baseType = kv.Key;
            if (baseType.IsAssignableFrom(exType))
                return kv.Value.Invoke(ex);
        }
        foreach (var kv in internalException)
        {
            var baseType = kv.Key;
            if (baseType.IsAssignableFrom(exType))
                return kv.Value.Invoke(ex);
        }
        return new CodedExceptionPayload("UnknownException", "Internal system unknown exception occured.", ExceptionProvenencePayload.Unknown);
    }
    internal static void UseLayerExceptionHandler(this WebApplication app)
    {
        if (_exceptionHandlingEnable) return;
        _exceptionHandlingEnable = true;

        app.HandleSelfExceptions();
        app.UseExceptionHandler(errorApp =>
        {
            errorApp.Run(async context =>
            {
                var feature = context.Features.Get<IExceptionHandlerFeature>();
                var ex = feature?.Error;
                if (ex == null)
                    return;
                var error = GenerateCodedException(ex);
                context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(error);
            });
        });
    }
}
