// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Outlining.Regions;

namespace NetWasm.Compiler.Wasm.Outlining;

/// <summary>
/// Plans how one body's regions move into functions of their own (WasmOutlinePlan), and fails a region that cannot move
/// as it is: one that closes a construct it did not open, holds legacy exception handling, falls through anywhere but
/// into its block's end (out of a block with no results that is not a loop), branches out of itself with values or
/// through br_table, br_on_null, br_on_non_null or a try_table's catch, tail-calls where the function returns more than
/// the body's results, or keeps a local the body reads that is not a number or vector. An input is a local the region
/// may read before it writes it. A local written inside a construct counts as written only until the construct's end,
/// as WebAssembly's validation counts a non-defaultable local's initialization, so an input may be one the region
/// always writes first; the body passes it in all the same. Under a try_table or a legacy try, a handler may read what
/// the region wrote before an exception left it, which the function's locals no longer hold: unless the region says no
/// handler does (HandlersIgnoreRegionWrites), a local it writes must not be read outside it.
/// </summary>
internal sealed class WasmOutlineRegionAnalyzer(IOutlineDropChecker drops, ITailRegionPlanner tails)
    : IWasmOutlineRegionAnalyzer
{
    private const byte LocalGet = 0x20;

    private readonly IOutlineDropChecker _drops = drops ?? throw new ArgumentNullException(nameof(drops));
    private readonly ITailRegionPlanner _tails = tails ?? throw new ArgumentNullException(nameof(tails));

    public ImmutableArray<WasmOutlinePlan> Analyze(
        WasmBody body, ImmutableArray<WasmOutlineRegion> regions, Func<uint, bool> takesAndReturnsNothing)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(takesAndReturnsNothing);
        // Each local's local.gets in the whole body, and whether a local counts as written at the instruction a
        // region's walk is at, cleared after each region.
        var reads = new int[body.Locals.Length];
        for (var instruction = 0; instruction < body.Instructions.Length; instruction++)
        {
            if (body.Instructions[instruction].Opcode == LocalGet) reads[OutlineOperands.Local(body, instruction)]++;
        }
        var state = new OutlineBodyState(body, reads, new bool[body.Locals.Length]);
        var plans = ImmutableArray.CreateBuilder<WasmOutlinePlan>(regions.Length);
        var after = 0;
        foreach (var region in regions)
        {
            if (region.Start < after) throw OutlineFailure.Of(region, "overlaps the region before it or comes before it");
            _drops.Check(body, region, takesAndReturnsNothing);
            switch (region.Kind)
            {
                case WasmOutlineRegionKind.Kept:
                    plans.Add(new(region, body.Instructions[region.Start].Depth, [], [], [], false, []));
                    after = region.Start + region.DropLeading;
                    break;
                case WasmOutlineRegionKind.Tail:
                    plans.Add(_tails.Plan(state, region));
                    after = region.End + 1;
                    break;
                default:
                    throw OutlineFailure.Of(region, "is of no kind the outliner knows");
            }
        }
        return plans.MoveToImmutable();
    }
}
