using System;

namespace LunaticPanel.Package.Tool.Payloads;

public sealed record PackageDownloadTargetResponse
{
    public string Target { get; init; } = default!;
}
