// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class RunningModuleWriterTests
{
    private static readonly IRunningModuleWriter Writer = RunningModuleWriterFactory.Create();
    private static readonly byte[] Nothing = [0x60, 0, 0];
    private static readonly byte[] TakesI32 = [0x60, 1, 0x7f, 0];
    private static readonly byte[] GivesI64 = [0x60, 0, 1, 0x7e];

    // The compiled module has its types and functions in another order: function 1 is the running module's 2, which now calls
    // the new function 2, and function 3 is the running module's 1, unchanged. The running module's 3 stays though nothing calls it.
    [Fact]
    public void AnEditIsWrittenAtTheRunningModulesIndices()
    {
        var running = Program([Nothing, TakesI32], [0, 0, 1], [2, 0, 0x0b], [4, 0, 0x10, 1, 0x0b], [3, 0, 0x01, 0x0b]);
        var compiled = Program([Nothing, GivesI64], [0, 1, 0], [4, 0, 0x10, 2, 0x0b], [4, 0, 0x42, 1, 0x0b], [2, 0, 0x0b]);

        var written = Writer.Write(new(running, compiled, Places((1, 2), (2, 4), (3, 1)), [new(8, [1, 2])]));

        Assert.Equal([2, 4], written.Changed);
        Assert.Equal(Module(Section(1, Vec(Nothing, TakesI32, GivesI64)), Section(2, Vec(Import)), Section(3, Vec(U(0), U(0), U(1), U(2))),
            Section(5, Vec(Limits(1))), Section(10, Vec([2, 0, 0x0b], [4, 0, 0x10, 4, 0x0b], [3, 0, 0x01, 0x0b], [4, 0, 0x42, 1, 0x0b])),
            Section(11, Vec([0, 0x41, 8, 0x0b, 2, 1, 2]))), written.Bytes);
    }

    // The running module has a type twice, and function 1 calls through the second; so does function 2,
    // which the edit gives a call through another type.
    [Fact]
    public void AFunctionThatNamesARepeatedTypeIsUnchanged()
    {
        var running = Program([Nothing, TakesI32, TakesI32], [0, 0], [5, 0, 0x11, 2, 0, 0x0b], [5, 0, 0x11, 2, 0, 0x0b]);
        var compiled = Program([TakesI32, Nothing], [1, 1], [5, 0, 0x11, 0, 0, 0x0b], [5, 0, 0x11, 1, 0, 0x0b]);

        var written = Writer.Write(new(running, compiled, Places((1, 1), (2, 2)), []));

        Assert.Equal([2], written.Changed);
        Assert.Equal(Program([Nothing, TakesI32, TakesI32], [0, 0], [5, 0, 0x11, 2, 0, 0x0b], [5, 0, 0x11, 0, 0, 0x0b]), written.Bytes);

        var same = Writer.Write(new(running, Program([TakesI32, Nothing], [1, 1], [5, 0, 0x11, 0, 0, 0x0b], [5, 0, 0x11, 0, 0, 0x0b]), Places((1, 1), (2, 2)), []));

        Assert.Empty(same.Changed);
        Assert.Equal(running, same.Bytes);
    }

    [Fact]
    public void FunctionsThatLeaveAGapAreRefused() => Assert.Contains("do not follow the running module's",
        Assert.Throws<CompilerException>(() => Writer.Write(new(Program([Nothing], [0], [2, 0, 0x0b]), Program([Nothing], [0], [2, 0, 0x0b]),
            Places((1, 3)), []))).Diagnostic.Message, StringComparison.Ordinal);

    [Fact]
    public void WhatItNeedsIsRequired()
    {
        Assert.Throws<ArgumentNullException>("request", () => Writer.Write(null!));
        Assert.Throws<ArgumentNullException>("data", () => new RunningModuleWriter(null!));
    }

    private static readonly byte[] Import = [1, (byte)'m', 1, (byte)'f', 0, 0];

    private static ImmutableDictionary<int, int> Places(params (int Compiled, int Running)[] functions) =>
        functions.ToImmutableDictionary(static function => function.Compiled, static function => function.Running);

    private static byte[] Program(byte[][] types, int[] functions, params byte[][] bodies) => Module(Section(1, Vec(types)), Section(2, Vec(Import)),
        Section(3, Vec([.. functions.Select(static type => U((uint)type))])), Section(5, Vec(Limits(1))), Section(10, Vec(bodies)));
}
