// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// The origins of the aliases on the stack and in the locals before an instruction of a block, whose stack's kinds after
// the instruction are known.
internal sealed record AliasState(
    ByRefBodyRequest Request,
    CilInstruction Instruction,
    IReadOnlyList<ImmutableHashSet<int>> Stack,
    IReadOnlyList<ImmutableHashSet<int>> Locals,
    ImmutableArray<ImmutableHashSet<int>> Consumed,
    ImmutableArray<CliValueKind> Outgoing);
