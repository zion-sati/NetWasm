// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal interface IYoungStackSynchronizer
{
    // Forgets the followed stack, which the next instruction starts with at its own depth; false at the end of the block,
    // where there is no next stack (default).
    bool Synchronize(List<YoungValue> stack, ImmutableArray<CliValueKind> next);
}
