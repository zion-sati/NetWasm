// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// What the rewrite does to each of MoveNext's instructions: removed, blocked as well (nothing kept may branch to it), or
// replaced.
internal sealed class MoveNextRewrite(int length)
{
    public bool[] Removed { get; } = new bool[length];

    public bool[] Blocked { get; } = new bool[length];

    public Dictionary<int, List<CilBodyElement>> Replaced { get; } = [];
}
