// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IYoungInstructionFollower
{
    // Applies the instruction to what is followed, given the stack the next instruction starts with (default at the end
    // of the block). False when the block's instructions cannot be followed past it.
    bool Follow(
        CilInstruction instruction,
        List<YoungValue> stack,
        HashSet<int> youngLocals,
        IReadOnlySet<int> exposed,
        SafepointRootMap? map,
        ImmutableArray<CliValueKind> next);
}
