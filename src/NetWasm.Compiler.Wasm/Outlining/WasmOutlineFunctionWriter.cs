// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Wasm.Outlining.WasmOutlineCode;

namespace NetWasm.Compiler.Wasm.Outlining;

/// <summary>
/// Writes a region's function (WasmOutlinePlan). The function takes the inputs, declares the region's other locals, and
/// runs the region past its dropped calls. A way out of the region becomes the function's return: of the body's results
/// when the region returns (zeros in their place for a branch out, when the region also returns), then of the outputs,
/// then of the way's number when there is more than one way. A br_if out becomes an if around that return, and a region
/// that falls into its block's end ends in the return of that way.
/// </summary>
internal sealed class WasmOutlineFunctionWriter(IWasmOutlineFunctionTypePlanner types) : IWasmOutlineFunctionWriter
{
    private const byte If = 0x04;
    private const byte End = 0x0B;
    private const byte Branch = 0x0C;
    private const byte BranchIf = 0x0D;
    private const byte Return = 0x0F;
    private const byte LocalGet = 0x20;
    private const byte LocalSet = 0x21;
    private const byte LocalTee = 0x22;
    private const byte I32Constant = 0x41;
    private const byte I64Constant = 0x42;
    private const byte F32Constant = 0x43;
    private const byte F64Constant = 0x44;
    private const byte SimdPrefix = 0xFD;
    private const byte V128Constant = 0x0C;
    private const byte EmptyBlockType = 0x40;

    private readonly IWasmOutlineFunctionTypePlanner _types = types ?? throw new ArgumentNullException(nameof(types));

    public WasmFunctionDefinition Write(WasmBody body, WasmFunctionType parent, WasmOutlinePlan plan, string name)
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
                        WasmBranchLabels.Read(body.Bytes, current.Offset, labels);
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

        var type = _types.Plan(body, parent, plan);
        return new(name, type, code.WrittenSpan.ToArray())
        {
            IsNoInlining = true,
            CallSites = body.CallSites.IsEmpty
                ? []
                : body.CallSites[body.CallsBefore[region.Start + region.DropLeading]..body.CallsBefore[region.End + 1]],
        };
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
}
