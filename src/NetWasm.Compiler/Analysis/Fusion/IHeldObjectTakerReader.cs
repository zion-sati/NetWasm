// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IHeldObjectTakerReader
{
    // The types of the values above the one the instruction at `load` pushed, bottom first, as the instruction at `taker`
    // takes them all: a field's store, whose object it is, or a call, one of whose arguments it is. Null for any other taker.
    // The producers are those of what is on the stack there.
    ImmutableArray<CliTypeIdentity>? Read(ImmutableArray<CilInstruction> instructions, int taker, ImmutableArray<int> producers, int load);
}
