// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Marks what an instruction does to the aliases it uses, and tells the origins of the value it leaves.
internal interface IByRefInstructionApplier
{
    ImmutableHashSet<int> Apply(AliasState state, ByRefEffectMarks marks);
}
