using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LunaticPanel.Core.Abstraction.Extensions;

public static class JsonCommonExt
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        NewLine = "\n",
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };
}
