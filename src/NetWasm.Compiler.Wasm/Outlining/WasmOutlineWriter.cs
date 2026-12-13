// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Outlining;

// A body with its regions replaced, and the sites of its calls in body order.
internal readonly record struct WasmOutlinedBody(byte[] Body, ImmutableArray<long> CallSites);

/// <summary>
/// Writes a region's function and the body that calls it (WasmOutlinePlan). The function takes the inputs, declares the
/// region's other locals, and runs the region past its dropped calls. A way out of the region becomes the function's
/// return: of the body's results when the region returns (zeros in their place for a branch out, when the region also
/// returns), then of the outputs, then of the way's number when there is more than one way. A br_if out becomes an if
/// around that return, and a region that falls into its block's end ends in the return of that way. In the body, the
/// region becomes the inputs' local.gets and the call; the body stores the outputs back and goes the way the number
/// names, branching to the construct (br_if for each way but the last, br or return for the last), or traps when the
/// region has no way out. The number goes through a local the body declares past its others. A kept region loses only
/// its dropped calls.
/// </summary>
internal static class WasmOutlineWriter
{
    private const byte Unreachable = 0x00;
    private const byte If = 0x04;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte Return = 0x0F;
    private const byte Call = 0x10;
    private const byte ReturnCall = 0x12;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte I32Constant = 0x41;
    private const byte I64Constant = 0x42;
    private const byte F32Constant = 0x43;
    private const byte F64Constant = 0x44;
    private const byte I32Equal = 0x46;
    private const byte SimdPrefix = 0xFD;
    private const byte V128Constant = 0x0C;
    private const byte EmptyBlockType = 0x40;

    // The region's function.
    public static WasmFunctionDefinition Function(WasmBody body, WasmFunctionType parent, WasmOutlinePlan plan, string name)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(plan);
        var region = plan.Region;
        var locals = new Dictionary<int, int>();
        foreach (var input in plan.Inputs) locals.Add(input, locals.Count);
        foreach (var local in plan.Locals) locals.Add(local, locals.Count);

        var code = new ArrayBufferWriter<byte>();
        // The declared locals, a group for each run of one type.
        var groups = new List<(int Count, WasmValueType Type)>();
        foreach (var local in plan.Locals)
        {
            var declared = body.Locals[local];
            if (groups.Count != 0 && groups[^1].Type == declared) groups[^1] = (groups[^1].Count + 1, declared);
            else groups.Add((1, declared));
        }
        Unsigned(code, (uint)groups.Count);
        foreach (var group in groups)
        {
            Unsigned(code, (uint)group.Count);
            code.Write([(byte)group.Type]);
        }

        var labels = new List<uint>(1);
        for (var instruction = region.Start + region.DropLeading; instruction <= region.End; instruction++)
        {
            var current = body.Instructions[instruction];
            switch (current.Opcode)
            {
                case LocalGet or LocalSet or LocalTee:
                    code.Write([current.Opcode]);
                    Unsigned(code, (uint)locals[(int)body.Instructions[instruction].Index]);
                    continue;
                case Return:
                    WayOut(code, plan, locals, -1);
                    continue;
                case Branch or BranchIf:
                    {
                        labels.Clear();
                        WasmIndexOperandScanner.BranchLabels(body.Bytes, current.Offset, labels);
                        var target = current.Depth - 1 - (int)labels[0];
                        if (target >= plan.Depth) break;
                        if (current.Opcode == BranchIf) code.Write([If, EmptyBlockType]);
                        if (target >= 0 && plan.Returns) Zeros(code, body.Results);
                        WayOut(code, plan, locals, target);
                        if (current.Opcode == BranchIf) code.Write([End]);
                        continue;
                    }
            }
            code.Write(body.Bytes.AsSpan(current.Offset, current.Length));
        }
        if (plan.FallsThrough)
        {
            if (plan.Depth > 0 && plan.Returns) Zeros(code, body.Results);
            WayOut(code, plan, locals, plan.Depth - 1);
        }
        code.Write([End]);

        // A list rather than conditional ImmutableArray spreads: NativeAOT-LLVM, which compiles this compiler for the
        // browser, crashes on those (https://github.com/dotnet/runtimelab/issues/3329).
        List<CliValueKind> results = [];
        if (plan.Returns) results.AddRange(parent.Results);
        results.AddRange(plan.Outputs.Select(output => Kind(body.Locals[output])!.Value));
        if (plan.ReturnsWay) results.Add(CliValueKind.I4);
        var type = new WasmFunctionType(
            [.. plan.Inputs.Select(input => input < body.ParameterCount ? parent.Parameters[input] : Kind(body.Locals[input])!.Value)],
            results.Count == 0 ? CliValueKind.Void : results[0])
        {
            MoreResults = [.. results.Skip(1)],
        };
        return new(name, type, code.WrittenSpan.ToArray())
        {
            IsNoInlining = true,
            CallSites = body.CallSites.IsEmpty
                ? []
                : body.CallSites[body.CallsBefore[region.Start + region.DropLeading]..body.CallsBefore[region.End + 1]],
        };
    }

    // The body with each region replaced: a Tail region by the call of its function, by the function's index in
    // functions, a Kept region by itself less its dropped calls.
    public static WasmOutlinedBody Body(WasmBody body, IReadOnlyList<WasmOutlinePlan> plans, IReadOnlyList<int> functions)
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

    // A way out of the region from inside its function: the outputs, the way's number when there is more than one, and
    // the return. The body's results are on the stack when the way is the region's return.
    private static void WayOut(ArrayBufferWriter<byte> code, WasmOutlinePlan plan, Dictionary<int, int> locals, int target)
    {
        foreach (var output in plan.Outputs) Instruction(code, LocalGet, (uint)locals[output]);
        if (plan.ReturnsWay)
        {
            code.Write([I32Constant]);
            Signed(code, (uint)plan.Way(target));
        }
        code.Write([Return]);
    }

    // Zeros of the body's results, which are numbers or vectors: WasmBody takes them from the CLI kinds of its function's
    // type.
    private static void Zeros(ArrayBufferWriter<byte> code, ImmutableArray<WasmValueType> types)
    {
        foreach (var type in types)
        {
            switch (type)
            {
                case WasmValueType.I32: code.Write([I32Constant, (byte)0x00]); break;
                case WasmValueType.I64: code.Write([I64Constant, (byte)0x00]); break;
                case WasmValueType.F32: code.Write(new byte[] { F32Constant, 0, 0, 0, 0 }); break;
                case WasmValueType.F64: code.Write(new byte[] { F64Constant, 0, 0, 0, 0, 0, 0, 0, 0 }); break;
                default:
                    code.Write([SimdPrefix, V128Constant]);
                    code.Write(new byte[16]);
                    break;
            }
        }
    }

    // The kind a local passes between functions as, or none for a local that cannot: the region analyzer fails a region
    // that would pass one.
    public static CliValueKind? Kind(WasmValueType type) => type switch
    {
        WasmValueType.I32 => CliValueKind.I4,
        WasmValueType.I64 => CliValueKind.I8,
        WasmValueType.F32 => CliValueKind.F4,
        WasmValueType.F64 => CliValueKind.F8,
        WasmValueType.V128 => CliValueKind.V128,
        _ => null,
    };

    // The sites of the body's calls from first up to end.
    private static void Sites(ImmutableArray<long>.Builder sites, WasmBody body, int first, int end)
    {
        if (body.CallSites.IsEmpty) return;
        for (var call = first; call < end; call++) sites.Add(body.CallSites[call]);
    }

    private static void Instruction(ArrayBufferWriter<byte> output, byte opcode, uint immediate)
    {
        output.Write([opcode]);
        Unsigned(output, immediate);
    }

    private static uint ReadUnsigned(byte[] bytes, ref int position)
    {
        uint value = 0;
        var shift = 0;
        byte current;
        do
        {
            current = bytes[position++];
            value |= (uint)(current & 0x7F) << shift;
            shift += 7;
        }
        while ((current & 0x80) != 0);
        return value;
    }

    private static void Unsigned(ArrayBufferWriter<byte> output, uint value)
    {
        do
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            if (value != 0) current |= 0x80;
            output.Write([current]);
        }
        while (value != 0);
    }

    // The signed LEB128 of a way's number, which is never negative.
    private static void Signed(ArrayBufferWriter<byte> output, uint value)
    {
        while (true)
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            var done = value == 0 && (current & 0x40) == 0;
            if (!done) current |= 0x80;
            output.Write([current]);
            if (done) return;
        }
    }
}
