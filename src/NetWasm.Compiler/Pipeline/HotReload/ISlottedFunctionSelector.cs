// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ISlottedFunctionSelector
{
    // The functions a patch may replace, by index in order; none outside a hot-reload build, which needs neither its
    // map nor its parts.
    ImmutableArray<int> Select(CompilerOptions options, ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics,
        FunctionIndexMap? functions, ModuleParts? parts);
}
