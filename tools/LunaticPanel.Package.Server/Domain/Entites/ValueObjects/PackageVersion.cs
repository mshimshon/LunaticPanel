using LunaticPanel.Package.Server.Domain.Validators;
using LunaticPanel.Package.Server.Domain.Validators.Exceptions;
using NuGet.Versioning;
using Octokit;
using System.Text.RegularExpressions;

namespace LunaticPanel.Package.Server.Domain.Entites.ValueObjects;

public sealed record PackageVersion
{
    public PackageVersion(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new PackageVersionRequiredException();
        else if (NuGetVersion.TryParse(value, out var version))
            _version = version;
        else
            throw new PackageVersionFormatViolationException(value);
    }
    private readonly NuGetVersion _version;
    public string Value => _version.ToString();
}
