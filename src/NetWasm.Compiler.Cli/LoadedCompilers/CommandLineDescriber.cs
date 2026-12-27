// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class CommandLineDescriber : ICommandLineDescriber
{
    private static readonly FrozenSet<string> Tools =
        new[] { "wasmtools", "wasmtoolsnode", "wasmtoolscommand", "wasmtoolsmodule" }.ToFrozenSet(StringComparer.Ordinal);

    public IEnumerable<string> Describe(NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return
        [
            .. LoadedCompilerOptions.OfTheCompile(arguments).Select(static option => option.Spelling),
            .. arguments.Inputs,
            .. arguments.Options.Where(static option => Tools.Contains(option.Name)).Select(static option => Stamp(option.Value)),
        ];
    }

    private static string Stamp(string? value) =>
        value is not null && NwcQuotedText.Unquote(value) is { Length: > 0 } path && new FileInfo(path) is { Exists: true } file
        ? string.Create(CultureInfo.InvariantCulture, $"{file.Length} {file.LastWriteTimeUtc.Ticks}")
        : "absent";
}
