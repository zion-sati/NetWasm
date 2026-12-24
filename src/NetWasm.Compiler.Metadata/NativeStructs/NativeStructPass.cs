// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// What one planning pass knows and records: the target's pointer size; Structure when Marshal's structure members plan it,
// not a stub; the types being planned; and why the plan failed, as NativeStructurePlan reports it.
internal sealed class NativeStructPass(int pointerSize, bool structure)
{
    public int PointerSize { get; } = pointerSize;
    public bool Structure { get; } = structure;
    public HashSet<string> Active { get; } = [];
    public bool Rejected { get; set; }
    public bool InvalidBase { get; set; }
}
