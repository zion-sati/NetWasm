// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IServedCompileRunner
{
    // The lines the compile shows, or null if it is not one the loaded compiler does: a full one, or one that fails.
    ImmutableArray<string>? Run(LoadedCompilerStart start, LoadedCompilerRequest request);
}
