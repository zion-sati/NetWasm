// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed record ForwardedUse(int Load, ForwardedCall Call);

internal sealed record ReturnedUse(int Load, int Return);

internal sealed record StoredUse(int Load, int Store);

// An argument address at the offset that goes to field loads; Last is the index of the last instruction it spans.
internal sealed record FieldReadUse(int Load, ImmutableArray<ParameterFieldLoad> Loads, int Last);

// The uses of an argument that read it in place: the whole loads a call takes, a ret returns, an stloc stores, and the
// addresses field loads take. A load names the offset of the instruction that loads the argument.
internal sealed record FieldArgumentUses(
    ImmutableArray<ForwardedUse> Forwards,
    ImmutableArray<ReturnedUse> Returns,
    ImmutableArray<StoredUse> Stores,
    ImmutableArray<FieldReadUse> Reads);
