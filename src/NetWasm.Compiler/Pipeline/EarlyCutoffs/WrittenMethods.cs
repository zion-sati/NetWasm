// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The methods an edit writes the code of, analyzed, and which of them the last full compile did not have, by name.
/// </summary>
internal sealed record WrittenMethods(EditedMethods Analyzed, ImmutableDictionary<string, CompiledMethodKey> Appended)
{
    // The shared dispatch functions their virtual calls need that the last full compile wrote for fewer receivers, or not at all.
    public ImmutableArray<SharedVirtualDispatchPlan> Dispatches { get; init; } = [];
}
