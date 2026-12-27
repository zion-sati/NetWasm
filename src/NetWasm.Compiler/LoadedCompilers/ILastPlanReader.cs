// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface ILastPlanReader
{
    // The plans of the last compile, or none where they cannot be held for the next one.
    HeldPlans? Read(CompilerOptions options, LastCompilationInputs last, UnitKeptCompile kept);
}
