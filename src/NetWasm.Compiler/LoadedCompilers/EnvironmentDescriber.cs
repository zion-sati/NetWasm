// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class EnvironmentDescriber : IEnvironmentDescriber
{
    private static readonly FrozenSet<string> Names = new[]
    {
        "TMPDIR", "TMP", "TEMP", "HOME", "XDG_DATA_HOME", "USERPROFILE", "PATH", "LANG", "LANGUAGE", "NODE_OPTIONS", "NODE_PATH", "BINARYEN_CORES",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // LC_: the culture. COMPlus_: .NET's older prefix.
    private static readonly string[] Prefixes = ["NETWASM_", "DOTNET_", "COMPlus_", "LC_"];

    // Those of `dotnet watch`, which counts its builds in one, and of the command line tool, which sets the last one for each build
    // and for nothing else that it starts.
    private static readonly string[] Others = ["DOTNET_WATCH", "DOTNET_CLI_", "DOTNET_LAUNCH_PROFILE", "DOTNET_HOTRELOAD_", "DOTNET_NUGET_SIGNATURE_VERIFICATION"];

    public IEnumerable<string> Describe(IReadOnlyDictionary<string, string> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        return variables.Where(static variable => IsRead(variable.Key)).OrderBy(static variable => variable.Key, StringComparer.Ordinal)
            .SelectMany(static variable => new[] { variable.Key, variable.Value });
    }

    private static bool IsRead(string name) => Names.Contains(name) || (Starts(name, Prefixes) && !Starts(name, Others));

    private static bool Starts(string name, string[] prefixes) =>
        prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
