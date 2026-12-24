// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Finds the call an await at an index takes through ConfigureAwait, when the call finder accepts it; or null.
internal interface IConfiguredCallFinder
{
    ConfiguredCall? Find(ImmutableArray<CilInstruction> instructions, int index, HashSet<int> targets, bool[] configuringLocals,
        IAwaitedCallFinder calls);
}
