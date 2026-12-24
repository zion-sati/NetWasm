// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A view load into a struct local: the view and the load, and the ldloca of a local of the viewed type that the view
// alone takes, if its address is one.
internal sealed record StructViewLoad(int? LocalAddress, int View, int Load);

// What the uses of one struct local read so far (IStructViewUseReader), and whether one keeps its type.
internal sealed class StructViewLocalUses
{
    public bool Kept { get; set; }

    // The types views of the local read it as, and view loads into it read from.
    public HashSet<CliTypeIdentity> Targets { get; } = [];

    // The views (and AsRef calls) that go.
    public List<int> Dropped { get; } = [];

    public List<int> Clears { get; } = [];

    public List<StructViewLoad> Loads { get; } = [];

    // The locals the local is copied from or into.
    public List<int> Copies { get; } = [];
}
