// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class ModuleInterfaceComparerTests
{
    private static readonly IModuleInterfaceComparer Comparer = ModuleInterfaceComparerFactory.Create();
    private static readonly byte[] Nothing = [0x60, 0, 0];
    private static readonly byte[] TakesI32 = [0x60, 1, 0x7f, 0];
    private static readonly byte[] ImportsF = [1, (byte)'m', 1, (byte)'f', 0, 0], ImportsG = [1, (byte)'m', 1, (byte)'g', 0, 0];
    private static readonly byte[] ImportsMemory = [1, (byte)'m', 1, (byte)'s', 2, 0, 1];
    private static readonly byte[] Global = [0x7f, 1, 0x41, 0, 0x0b], WideGlobal = [0x7e, 1, 0x42, 0, 0x0b];
    private static readonly ImmutableDictionary<int, int> Swapped =
        ImmutableDictionary<int, int>.Empty.Add(1, 2).Add(2, 1).Add(3, 3);

    private static readonly byte[] Running = Program(ImportsF, Global, exported: 2, start: 1, [Nothing, TakesI32], 0, 1);

    // Its functions changed places, its types another order, and it has a function more.
    [Fact]
    public void TheSameInterfaceAtOtherIndicesIsNoDifference() => Assert.Null(
        Comparer.Difference(Running, Program([.. ImportsF[..^1], 1], Global, exported: 1, start: 2, [TakesI32, Nothing], 0, 1, 1), Swapped));

    public static TheoryData<byte[], string> Differences => new()
    {
        { Program(ImportsG, Global, 1, 2, [Nothing, TakesI32], 1, 0), "imports (m.f, m.g)" },
        { Program([.. ImportsF[..^1], 1], Global, 1, 2, [Nothing, TakesI32], 1, 0), "imports" },
        { Program(ImportsMemory, Global, 1, 2, [Nothing, TakesI32], 1, 0), "imports (m.f, m.s)" },
        { Program(ImportsF, WideGlobal, 1, 2, [Nothing, TakesI32], 1, 0), "memories, tables, globals or tags" },
        { Program(ImportsF, Global, 2, 2, [Nothing, TakesI32], 1, 0), "exports" },
        { Program(ImportsF, Global, 1, null, [Nothing, TakesI32], 1, 0), "exports" },
        { Program(ImportsF, Global, 1, 2, [Nothing, TakesI32], 0, 0), "signatures" },
    };

    [Theory]
    [MemberData(nameof(Differences))]
    public void WhatDiffersIsNamed(byte[] compiled, string expected) => Assert.Equal(expected, Comparer.Difference(Running, compiled, Swapped));

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("running", () => Comparer.Difference(null!, Running, Swapped));
        Assert.Throws<ArgumentNullException>("compiled", () => Comparer.Difference(Running, null!, Swapped));
        Assert.Throws<ArgumentNullException>("functions", () => Comparer.Difference(Running, Running, null!));
    }

    private static byte[] Program(byte[] import, byte[] global, uint exported, uint? start, byte[][] types, params int[] functions) => Module(
    [
        Section(1, Vec(types)), Section(2, Vec(import)), Section(3, Vec([.. functions.Select(static type => U((uint)type))])),
        Section(4, Vec([0x70, 0, 1])), Section(5, Vec(Limits(1))), Section(6, Vec(global)), Section(7, Vec([1, (byte)'e', 0, .. U(exported)], [1, (byte)'s', 2, 0])),
        .. start is { } index ? new[] { Section(8, U(index)) } : [], Section(10, Vec([.. functions.Select(static _ => new byte[] { 2, 0, 0x0b })])),
    ]);
}
