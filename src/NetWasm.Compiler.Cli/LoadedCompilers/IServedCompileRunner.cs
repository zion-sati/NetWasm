// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IServedCompileRunner
{
    // The lines the compile shows, or null if it is a full one or fails. What it keeps for the next edit is left to do.
    ImmutableArray<string>? Run(ImmutableArray<string> arguments, LoadedCompilerRequest request, IProjectFilesGuard guard);
}
