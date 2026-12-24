// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Wasm.Outlining.WasmOutlineCode;

namespace NetWasm.Compiler.Wasm.Outlining;

/// <summary>
/// Writes the body that calls its regions' functions (WasmOutlinePlan). A region becomes the inputs' local.gets and the
/// call; the body stores the outputs back and goes the way the number names, branching to the construct (br_if for each
/// way but the last, br or return for the last), or traps when the region has no way out. The number goes through a
/// local the body declares past its others. A kept region loses only its dropped calls.
/// </summary>
internal sealed class WasmOutlinedBodyWriter : IWasmOutlinedBodyWriter
{
    private const byte Unreachable = 0x00;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte Return = 0x0F;
    private const byte Call = 0x10;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte I32Constant = 0x41;
    private const byte I32Equal = 0x46;

    public WasmOutlinedBody Write(WasmBody body, IReadOnlyList<WasmOutlinePlan> plans, IReadOnlyList<int> functions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(functions);
        var bytes = body.Bytes;
        var output = new ArrayBufferWriter<byte>(bytes.Length);
        // The way's number goes through a local past the body's others.
        var way = body.Locals.Length;
        if (plans.Any(static plan => plan.Region.Kind == WasmOutlineRegionKind.Tail && plan.ReturnsWay))
        {
            var position = 0;
            var groups = ReadUnsigned(bytes, ref position);
            Unsigned(output, groups + 1);
            output.Write(bytes.AsSpan(position, body.CodeStart - position));
            output.Write([(byte)0x01, (byte)WasmValueType.I32]);
        }
        else
        {
            output.Write(bytes.AsSpan(0, body.CodeStart));
        }

        var sites = ImmutableArray.CreateBuilder<long>();
        var copied = body.CodeStart;
        var call = 0;
        for (var index = 0; index < plans.Count; index++)
        {
            var plan = plans[index];
            var region = plan.Region;
            var start = body.Instructions[region.Start];
            output.Write(bytes.AsSpan(copied, start.Offset - copied));
            Sites(sites, body, call, body.CallsBefore[region.Start]);
            if (region.Kind == WasmOutlineRegionKind.Kept)
            {
                copied = body.Instructions[region.Start + region.DropLeading].Offset;
                call = body.CallsBefore[region.Start + region.DropLeading];
                continue;
            }
            foreach (var input in plan.Inputs) Instruction(output, LocalGet, (uint)input);
            Instruction(output, Call, (uint)functions[index]);
            if (!body.CallSites.IsEmpty) sites.Add(0);
            if (plan.ReturnsWay) Instruction(output, LocalSet, (uint)way);
            for (var at = plan.Outputs.Length - 1; at >= 0; at--) Instruction(output, LocalSet, (uint)plan.Outputs[at]);
            var ways = plan.Returns ? [-1, .. plan.Exits] : plan.Exits;
            if (ways.IsEmpty) output.Write([Unreachable]);
            for (var at = 0; at < ways.Length; at++)
            {
                var label = ways[at] < 0 ? plan.Depth : plan.Depth - 1 - ways[at];
                if (at < ways.Length - 1)
                {
                    Instruction(output, LocalGet, (uint)way);
                    output.Write([I32Constant]);
                    Signed(output, (uint)at);
                    output.Write([I32Equal]);
                    Instruction(output, BranchIf, (uint)label);
                }
                else if (ways[at] < 0)
                {
                    output.Write([Return]);
                }
                else
                {
                    Instruction(output, Branch, (uint)label);
                }
            }
            var end = body.Instructions[region.End];
            copied = end.Offset + end.Length;
            call = body.CallsBefore[region.End + 1];
        }
        output.Write(bytes.AsSpan(copied, bytes.Length - copied));
        Sites(sites, body, call, body.CallsBefore[body.Instructions.Length]);
        return new(output.WrittenSpan.ToArray(), body.CallSites.IsEmpty ? [] : sites.ToImmutable());
    }

    // The sites of the body's calls from first up to end.
    private static void Sites(ImmutableArray<long>.Builder sites, WasmBody body, int first, int end)
    {
        if (body.CallSites.IsEmpty) return;
        for (var call = first; call < end; call++) sites.Add(body.CallSites[call]);
    }
}
