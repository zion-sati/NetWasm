// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IReplacementLabeler
{
    // A replacement written against MoveNext's numbering, in the draft's terms: its locals and labels.
    CilBodyElement Label(CilBodyElement element, ImmutableArray<CilBodyLocal> locals, ImmutableDictionary<int, CilBodyLabel> labels);
}
