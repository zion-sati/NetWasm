// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal sealed class TailRegionPlanner(ITailRegionBoundsReader regionBounds, ITailRegionFlowReader flows) : ITailRegionPlanner
{
    private const byte Loop = 0x03;
    private const byte EmptyBlockType = 0x40;

    private readonly ITailRegionBoundsReader _bounds = regionBounds ??
        throw new ArgumentNullException(nameof(regionBounds));
    private readonly ITailRegionFlowReader _flows = flows ?? throw new ArgumentNullException(nameof(flows));

    public WasmOutlinePlan Plan(OutlineBodyState state, WasmOutlineRegion region)
    {
        var body = state.Body;
        var instructions = body.Instructions;
        var bounds = _bounds.Read(body, region);
        var depth = bounds.Depth;
        var flow = _flows.Read(state, region, bounds);
        var inputs = flow.Inputs;
        var exits = flow.Exits;
        var returns = flow.Returns;
        if (bounds.FallsThrough)
        {
            var target = depth - 1;
            if (target < 0) returns = true;
            else if (instructions[bounds.Around[target]].Opcode == Loop)
            {
                throw OutlineFailure.Of(region, "falls out of a loop's body, which no branch to the loop does");
            }
            else if (OutlineOperands.BlockType(body, bounds.Around[target]) != EmptyBlockType)
            {
                throw OutlineFailure.Of(region, "falls out of its block with values");
            }
            else exits.Add(target);
        }

        // The locals the region writes that the body reads outside it.
        var readOutside = flow.Written.Where(local => state.Reads[local] > flow.ReadsInside.GetValueOrDefault(local)).Order()
            .ToImmutableArray();
        var outputs = exits.Count == 0 ? [] : readOutside;
        if (bounds.UnderTry && !region.HandlersIgnoreRegionWrites && !readOutside.IsEmpty)
        {
            throw OutlineFailure.Of(region, $"writes local {readOutside[0]} inside a try, and the body reads it outside the region");
        }
        foreach (var output in outputs) inputs.Add(output);
        if (flow.TailCalls && (!outputs.IsEmpty || exits.Count != 0))
        {
            throw OutlineFailure.Of(region, "tail-calls, but returns more than the body's results");
        }
        foreach (var local in inputs.Concat(outputs))
        {
            if (WasmOutlineLocalKinds.Of(body.Locals[local]) is null)
            {
                throw OutlineFailure.Of(region, $"passes local {local} of type 0x{(byte)body.Locals[local]:x2}, no number or vector");
            }
        }
        return new(region, depth, [.. inputs], outputs, [.. flow.Used.Where(local => !inputs.Contains(local))], returns,
            [.. exits])
        {
            FallsThrough = bounds.FallsThrough,
        };
    }
}
