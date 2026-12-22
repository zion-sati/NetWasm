// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Outlining;

// How a region moves into a function of its own (IWasmOutlineRegionAnalyzer). Depth is the region's depth in the body.
// Inputs are the body's locals the function takes, in local order; Outputs, the ones it gives back for the body to read
// on after a branch out of the region, each one an input too. Locals are the other body locals the region uses, which
// the function declares. Returns says whether the region returns from the body, and Exits names the constructs it
// branches out to, by depth, in ascending order. Each way out has a number, the region's return first: the function
// returns the body's results when the region returns, then the outputs, then the way's number when there is more than
// one way.
internal sealed record WasmOutlinePlan(
    WasmOutlineRegion Region,
    int Depth,
    ImmutableArray<int> Inputs,
    ImmutableArray<int> Outputs,
    ImmutableArray<int> Locals,
    bool Returns,
    ImmutableArray<int> Exits)
{
    // Whether the region's last instruction falls into its block's end: a way out to the construct around the region,
    // or the region's return when it is at the body's top level.
    public bool FallsThrough { get; init; }

    public int Ways => (Returns ? 1 : 0) + Exits.Length;

    // Whether the function returns the number of the way out the region took.
    public bool ReturnsWay => Ways > 1;

    // A way's number: the return's, or a construct's the region branches out to.
    public int Way(int target) => target < 0 ? 0 : (Returns ? 1 : 0) + Exits.IndexOf(target);
}
