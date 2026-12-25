// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningRegistrationPlanner
{
    // The calls that tell the running program's runtime of the types and Type objects it lacks, or why nothing can.
    CutoffFinding<PatchStartCalls> Plan(RunningProgram running, ManagedLayoutSnapshot layouts, RuntimeImportSelection imports);
}

internal sealed record PatchStartCalls(ImmutableArray<PatchStartCall> Calls);
