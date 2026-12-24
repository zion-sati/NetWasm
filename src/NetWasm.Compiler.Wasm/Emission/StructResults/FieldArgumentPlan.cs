// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// How a method receives its struct arguments that the convention passes by their fields (StructParameters): each
// argument's first Wasm parameter; those whose fields the entry stores into a frame copy (Copied); and those read in
// place from their parameters (InPlace), with the field loads that read a parameter, the whole loads a call takes as
// an argument (Forwarded, pushing the parameters), a ret returns (Returned) or an stloc stores into a value local in
// the frame (Stored, writing the parameters into the local's fields), and the arguments used only in the entry block
// before anything that could collect (Confined), which are no root.
internal sealed record FieldArgumentPlan(
    ImmutableArray<int> ArgumentParameters,
    ImmutableDictionary<int, FieldArgument> Copied,
    ImmutableDictionary<int, FieldArgument> InPlace,
    ImmutableHashSet<int> FieldAddresses,
    ImmutableDictionary<int, (int Parameter, CliValueKind Kind)> FieldLoads,
    ImmutableDictionary<(int Call, int Argument), int> Forwarded,
    ImmutableHashSet<int> ForwardedLoads,
    ImmutableDictionary<int, int> Returned,
    ImmutableHashSet<int> Confined)
{
    // The stloc offsets that store an argument in place whole into a value local, and the argument each stores.
    public ImmutableDictionary<int, int> Stored { get; init; } = ImmutableDictionary<int, int>.Empty;
}
