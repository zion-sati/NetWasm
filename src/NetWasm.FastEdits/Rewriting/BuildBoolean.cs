// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Rewriting;

/// <summary>Reads a value as MSBuild does when it gives one to a task. A project may say "yes" where .NET knows only "true".</summary>
internal static class BuildBoolean
{
    public static bool Parse(string value) => value.ToUpperInvariant() switch
    {
        "TRUE" or "ON" or "YES" or "!FALSE" or "!OFF" or "!NO" => true,
        "FALSE" or "OFF" or "NO" or "!TRUE" or "!ON" or "!YES" => false,
        _ => throw new NoFastEditsException($"The build has the value {value} where Avalonia's step takes true or false."),
    };
}
