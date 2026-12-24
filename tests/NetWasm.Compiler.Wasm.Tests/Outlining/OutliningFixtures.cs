// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Outlining;
using NetWasm.Compiler.Wasm.Outlining.Regions;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

// Bodies written instruction by instruction, and the outliner as the compiler composes it. Call calls function 1.
internal static class OutliningFixtures
{
    public static readonly WasmFunctionType Unary = WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4);
    public static readonly byte[] Call = [0x10, 1];
    public static readonly byte[] End = [0x0B];
    public static readonly byte[] Block = [0x02, 0x40];
    public static readonly byte[] If = [0x04, 0x40];
    public static readonly byte[] Return = [0x0F];

    public static WasmFunctionOutliner Outliner() => new(new RecordingLayoutProvider(), Analyzer(),
        new WasmOutlinedBodyWriter(), new WasmOutlineFunctionWriter(new WasmOutlineFunctionTypePlanner()));

    public static WasmOutlineRegionAnalyzer Analyzer() => new(new OutlineDropChecker(), new TailRegionPlanner(
        new TailRegionBoundsReader(), new TailRegionFlowReader(new OutlineOpenerChecker(), new OutlineBranchReader())));

    // The body of a function of an i32 that returns one.
    public static WasmBody Read(byte[] body, WasmFunctionType? type = null, ImmutableArray<long> sites = default) =>
        new(new("region", type ?? Unary, body) { CallSites = sites.IsDefault ? [] : sites }, WasmTargetLayout.Wasm32);

    public static WasmOutlineRegion Region(int start, int end, int drop = 0,
        WasmOutlineRegionKind kind = WasmOutlineRegionKind.Tail, bool ignoreWrites = false) =>
        new(start, end, kind, drop, ignoreWrites);

    public static byte[] Get(int local) => [0x20, (byte)local];

    public static byte[] Set(int local) => [0x21, (byte)local];

    public static byte[] Tee(int local) => [0x22, (byte)local];

    public static byte[] Br(int label) => [0x0C, (byte)label];

    public static byte[] BrIf(int label) => [0x0D, (byte)label];

    public static byte[] Const(int value)
    {
        var bytes = new List<byte> { 0x41 };
        while (true)
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            var done = value == 0 && (current & 0x40) == 0 || value == -1 && (current & 0x40) != 0;
            bytes.Add(done ? current : (byte)(current | 0x80));
            if (done) return [.. bytes];
        }
    }

    // One local of each type, in order.
    public static byte[] Leb(int value)
    {
        var bytes = new List<byte>();
        do
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            bytes.Add(value == 0 ? current : (byte)(current | 0x80));
        }
        while (value != 0);
        return [.. bytes];
    }

    public static byte[] Locals(params byte[] types) => [(byte)types.Length, .. types.SelectMany(static type => new byte[] { 1, type })];

    public static byte[] Body(byte[] locals, params byte[][] code) => [.. locals, .. code.SelectMany(static part => part), 0x0B];
}
