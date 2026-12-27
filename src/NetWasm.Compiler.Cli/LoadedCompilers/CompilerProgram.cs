// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>How this nwc was started: its program and, where .NET's own program runs it, the arguments before nwc's. Paths
/// on its command line start at the working folder, which is the project's.</summary>
internal sealed record CompilerProgram(string Path, ImmutableArray<string> Arguments, string Folder, string WorkingFolder)
{
    // `dotnet nwc.dll` runs a small nwc: the program is .NET's, and nwc its first argument.
    public static CompilerProgram Started(string path, string first) =>
        new(path, first.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? [first] : [], AppContext.BaseDirectory, Environment.CurrentDirectory);
}
