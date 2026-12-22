// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Marks what a call does to the aliases it is given, and tells the origins its result may alias.
internal interface IManagedCallEffectApplier
{
    ImmutableHashSet<int> Apply(
        ByRefBodyRequest request,
        CilInstruction instruction,
        IReadOnlyList<ImmutableHashSet<int>> stack,
        ByRefEffectMarks marks);
}
