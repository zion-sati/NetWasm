// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NetWasm.FastEdits.Compilation;

/// <summary>Reads the arguments as the C# compiler does, and refuses what this process would do in another way.</summary>
internal sealed class CompilerArgumentReader : ICompilerArgumentReader
{
    public CSharpCommandLineArguments Read(IReadOnlyList<string> arguments, string folder)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrEmpty(folder);
        // A build gives the items one by one, but with the quotes of a command line.
        var split = CommandLineParser.SplitCommandLineIntoArguments(string.Join(' ', arguments), removeHashComments: false);
        var read = CSharpCommandLineParser.Default.Parse(split, folder, sdkDirectory: null);
        if (read.Errors.FirstOrDefault(static error => error.Severity == DiagnosticSeverity.Error) is { } error) throw new BuildNeededException(error.ToString());
        if (read.OutputFileName is null) throw new BuildNeededException("The C# compiler's arguments name no output file.");
        // The C# compiler takes such a file once and warns. For it, names that differ only in case are one file everywhere.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (read.SourceFiles.FirstOrDefault(source => !seen.Add(Path.GetFullPath(source.Path, folder))) is { Path: { } twice }) throw new BuildNeededException($"{twice} is listed twice.");
        // The symbols go beside the assembly, as Avalonia's step and nwc read them.
        if (!read.EmitPdb || read.EmitOptions.DebugInformationFormat != Microsoft.CodeAnalysis.Emit.DebugInformationFormat.PortablePdb)
            throw new BuildNeededException("The project has no portable symbols beside its assembly (DebugType).");
        return read;
    }
}
