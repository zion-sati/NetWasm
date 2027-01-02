// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// What a patch tells the running program of the types it adds: the bytes of the type table that change and the types' Type
/// objects, the calls that make the runtime take both, and the names of the types, where the program has names.
/// </summary>
internal sealed record AppendedTypeData(ImmutableArray<DataSegment> Data, ImmutableArray<PatchStartCall> Registrations, ImmutableArray<RuntimeTypeSymbol> Names)
{
    // Where the Type objects lie that edits have added since the last full compile. A page that starts after the edit registers them.
    public ImmutableArray<TypeObjectRun> Objects { get; init; } = [];

    // The table of what shared arrays convert to, with the types that edits have added; null where they added none to it.
    public SharedArrayTargetTable? SharedArrays { get; init; }

    // The function that takes the names of types, by its index; none in a program that has it not.
    public int? NameReceiver { get; init; }
}
