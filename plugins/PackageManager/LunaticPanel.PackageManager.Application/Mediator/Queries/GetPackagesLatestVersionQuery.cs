using LunaticPanel.PackageManager.Application.Payloads;
using MaksimShimshon.Mediator;
using NuGet.Versioning;

namespace LunaticPanel.PackageManager.Application.Mediator.Queries;

public sealed record GetPackagesLatestVersionQuery(IEnumerable<string> Packages, NuGetVersion? PanelCompatibility = default)
    : IRequest<ICollection<PackageManifestPayload>>
{
}
