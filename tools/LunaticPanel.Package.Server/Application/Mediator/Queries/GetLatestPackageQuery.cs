using LunaticPanel.Package.Server.Application.Payloads;
using MaksimShimshon.Mediator;
using NuGet.Versioning;

namespace LunaticPanel.Package.Server.Application.Mediator.Queries;

public sealed record GetLatestPackageQuery(string Id, string? PanelCompatibility = default) : IRequest<ManifestPayload>
{

}
