// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CheckedAccesses;

// Replaces each access a function makes to memory with a call to its shape's checked function. It sees the finished
// bodies, so it checks an access whatever wrote it and whatever proof or test removed its own check. The checked
// functions follow every other function and move no index.
internal sealed class MemoryAccessInstrumenter(
    IMemoryAccessScanner scanner, ICheckedAccessFunctionBuilder checkedFunctions, ITargetLayout layouts) : IMemoryAccessInstrumenter
{
    private const byte Call = 0x10;
    private const byte I32Constant = 0x41;
    private const byte I64Constant = 0x42;

    private readonly IMemoryAccessScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly ICheckedAccessFunctionBuilder _checkedFunctions =
        checkedFunctions ?? throw new ArgumentNullException(nameof(checkedFunctions));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Instrument(List<WasmFunctionDefinition> functions, int importedFunctionCount, int checkFunction)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var scans = new ImmutableArray<MemoryAccess>[functions.Count];
        var failures = new InvalidDataException?[functions.Count];
        Parallel.For(0, functions.Count, function =>
        {
            try
            {
                scans[function] = functions[function].ClearsUnusedMemory ? [] : _scanner.Scan(functions[function].Body);
            }
            catch (InvalidDataException failure)
            {
                failures[function] = failure;
            }
        });
        // The first function's failure, whichever thread met it first.
        for (var function = 0; function < failures.Length; function++)
        {
            if (failures[function] is { } failure)
            {
                throw new InvalidOperationException(
                    $"The accesses of function {functions[function].Name} cannot be checked: {failure.Message}", failure);
            }
        }
        var shapes = scans.SelectMany(static scan => scan).Select(static access => access.Shape).Distinct()
            .OrderBy(static shape => shape.Opcode).ThenBy(static shape => shape.Lane).ThenBy(static shape => shape.Segment).ToArray();
        var indices = shapes
            .Select((shape, index) => (shape, Index: importedFunctionCount + functions.Count + index))
            .ToDictionary(static pair => pair.shape, static pair => pair.Index);
        var is64 = _layouts.Target.UsesMemory64;
        var rewritten = new WasmFunctionDefinition[functions.Count];
        Parallel.For(0, functions.Count, function =>
            rewritten[function] = Rewrite(functions[function], scans[function], indices, is64));
        for (var function = 0; function < rewritten.Length; function++) functions[function] = rewritten[function];
        functions.AddRange(shapes.Select(shape => _checkedFunctions.Build(shape, checkFunction)));
    }

    private static WasmFunctionDefinition Rewrite(
        WasmFunctionDefinition function, ImmutableArray<MemoryAccess> accesses, Dictionary<MemoryAccessShape, int> indices, bool is64)
    {
        if (accesses.IsEmpty) return function;
        var body = function.Body;
        var output = new ArrayBufferWriter<byte>(body.Length + 4 * accesses.Length);
        var copied = 0;
        foreach (var access in accesses)
        {
            output.Write(body.AsSpan(copied, access.Start - copied));
            if (access.Shape.Kind == MemoryAccessKind.Scalar)
            {
                output.Write([is64 ? I64Constant : I32Constant]);
                Signed(output, is64 ? (long)access.Offset : (int)(uint)access.Offset);
            }
            output.Write([Call]);
            Unsigned(output, (uint)indices[access.Shape]);
            copied = access.End;
        }
        output.Write(body.AsSpan(copied));
        return function with { Body = output.WrittenSpan.ToArray(), CallSites = Sites(function.CallSites, accesses) };
    }

    // The sites, with none for each call to a checked function.
    private static ImmutableArray<long> Sites(ImmutableArray<long> callSites, ImmutableArray<MemoryAccess> accesses)
    {
        if (callSites.IsEmpty) return callSites;
        var sites = ImmutableArray.CreateBuilder<long>(callSites.Length + accesses.Length);
        var copied = 0;
        foreach (var access in accesses)
        {
            sites.AddRange(callSites.AsSpan(copied, access.CallsBefore - copied));
            sites.Add(0);
            copied = access.CallsBefore;
        }
        sites.AddRange(callSites.AsSpan(copied..));
        return sites.MoveToImmutable();
    }

    private static void Unsigned(ArrayBufferWriter<byte> output, uint value)
    {
        for (; value > 0x7F; value >>= 7) output.Write([(byte)(value | 0x80)]);
        output.Write([(byte)value]);
    }

    private static void Signed(ArrayBufferWriter<byte> output, long value)
    {
        while (value is < -64 or > 63)
        {
            output.Write([(byte)(value | 0x80)]);
            value >>= 7;
        }
        output.Write([(byte)(value & 0x7F)]);
    }
}
