// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class ModulePatcherTests
{
    private static readonly IModulePatcher Patcher = ModulePatcherFactory.Create();
    private static readonly byte[] Nothing = [0x60, 0, 0];
    private static readonly byte[] TakesI32 = [0x60, 1, 0x7f, 0];
    private static readonly byte[] GivesI64 = [0x60, 0, 1, 0x7e];
    private static readonly byte[] Memory = Section(5, Vec(Limits(1)));
    private static readonly byte[] Own = [0x00, 0x41, 0x08, 0x0b, 1, 5];
    private static readonly byte[] Long = [0, .. Enumerable.Repeat((byte)1, 200), 0x0b];

    // Three functions of one type, and a custom section after their bodies.
    private static byte[] Three(params byte[][] bodies) =>
        Module(Section(1, Vec(Nothing)), Section(3, Vec(U(0), U(0), U(0))), Section(10, Vec([.. bodies.Select(Sized)])), Custom("name", [1]));

    private static byte[] Sized(byte[] body) => [.. U((uint)body.Length), .. body];

    // Each body alone, neighbors, and first and last: what stands between them keeps its bytes. A body of 128 bytes or more has a
    // length of two bytes.
    [Theory]
    [InlineData]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(2, 1, 0)]
    public void ABodyTakesThePlaceOfTheLast(params int[] positions)
    {
        byte[][] own = [[0, 0x0b], [0, 1, 0x0b], [0, 1, 1, 0x0b]];

        Assert.Equal(Three([.. own.Select((body, position) => positions.Contains(position) ? Long : body)]),
            Patcher.Patch(Three(own), new(positions.ToDictionary(static position => position, static _ => Long))));
    }

    // The caller writes into it.
    [Fact]
    public void ThePatchedModuleIsAnArrayOfItsOwn()
    {
        var module = Three([0, 0x0b], [0, 0x0b], [0, 0x0b]);

        var patched = Patcher.Patch(module, new(new Dictionary<int, byte[]>()));

        Assert.Equal(module, patched);
        Assert.NotSame(module, patched);
    }

    // A type the module has is used again, one it lacks is added once, and everything else keeps its bytes.
    [Fact]
    public void FunctionsAndDataFollowTheModulesOwn() => Assert.Equal(
        Module(Section(1, Vec(Nothing, TakesI32, GivesI64)), Section(3, Vec(U(1), U(0), U(2), U(2))), Memory,
            Section(10, Vec([3, 0, 0x01, 0x0b], [3, 0, 0x01, 0x0b], [4, 0, 0x42, 1, 0x0b], [4, 0, 0x42, 2, 0x0b])),
            Section(11, Vec(Own, [0x00, 0x41, 0xc0, 0x00, 0x0b, 2, 8, 9], [0x00, 0x41, 0x10, 0x0b, 0])), Custom("name", [1])),
        Patcher.Patch(
            Module(Section(1, Vec(Nothing, TakesI32)), Section(3, Vec(U(1))), Memory, Section(10, Vec([2, 0, 0x0b])),
                Section(11, Vec(Own)), Custom("name", [1])),
            new(new Dictionary<int, byte[]> { [0] = [0, 0x01, 0x0b] })
            {
                Functions = [new(Nothing, [0, 0x01, 0x0b]), new(GivesI64, [0, 0x42, 1, 0x0b]), new([.. GivesI64], [0, 0x42, 2, 0x0b])],
                Data = [new(64, [8, 9]), new(16, [])],
            }));

    // Calls in the added bodies name them by the place after the module's own; a function of one uses it again.
    [Fact]
    public void TheTypesThatCallsNameFollowTheModulesOwn() => Assert.Equal(
        Module(Section(1, Vec(Nothing, GivesI64, TakesI32)), Section(3, Vec(U(0), U(1), U(2))), Section(10, Vec([2, 0, 0x0b], [2, 0, 0x0b], [2, 0, 0x0b]))),
        Patcher.Patch(Module(Section(1, Vec(Nothing)), Section(3, Vec(U(0))), Section(10, Vec([2, 0, 0x0b]))),
            new(new Dictionary<int, byte[]>()) { CallTypes = [GivesI64], Functions = [new([.. GivesI64], [0, 0x0b]), new(TakesI32, [0, 0x0b])] }));

    // A 64-bit memory's segment has an i64 address.
    [Fact]
    public void AModuleWithoutDataGainsTheSection() => Assert.Equal(
        Module(Section(5, Vec([0x04, 1])), Section(11, Vec([0x00, 0x42, 0x10, 0x0b, 1, 7]))),
        Patcher.Patch(Module(Section(5, Vec([0x04, 1]))), new(new Dictionary<int, byte[]>()) { Data = [new(16, [7])] }));

    [Fact]
    public void AModuleThatCannotBeReadOrHasNoSuchFunctionGivesNone()
    {
        var one = new ModulePatch(new Dictionary<int, byte[]> { [1] = [0, 0x0b] });

        Assert.Null(Patcher.Patch([1, 2, 3], one));
        Assert.Null(Patcher.Patch(Module(Section(1, Vec(Nothing)), Section(3, Vec(U(0))), Section(10, Vec([2, 0, 0x0b]))), one));
        Assert.Null(Patcher.Patch(Module(Section(1, Vec(Nothing)), Section(3, Vec(U(0)))), new(new Dictionary<int, byte[]>())));
        Assert.Null(Patcher.Patch(Module(), new(new Dictionary<int, byte[]> { [-1] = [0, 0x0b] })));
    }

    [Fact]
    public void AModuleWithoutFunctionsCannotGainOne() => Assert.Equal("a hot-reload build needs a module that defines functions",
        Assert.Throws<CompilerException>(() => Patcher.Patch(Module(), new(new Dictionary<int, byte[]>()) { Functions = [new(Nothing, [0, 0x0b])] })).Diagnostic.Message);

    // The pieces repeat one array, so the test holds little of them.
    [Fact]
    public void AModuleThatDoesNotFitInAnArrayFails()
    {
        var (piece, pieces) = (new byte[1 << 20], new ModulePieces());
        for (var count = 0; count <= Array.MaxLength >> 20; count++) pieces.Add(piece);

        Assert.Equal("A patched module does not fit in one array.", Assert.Throws<InvalidOperationException>(pieces.ToArray).Message);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("application", () => Patcher.Patch(null!, new(new Dictionary<int, byte[]>())));
        Assert.Throws<ArgumentNullException>("patch", () => Patcher.Patch([], null!));
        Assert.Throws<ArgumentNullException>("data", () => new ModulePatcher(null!));
        Assert.Throws<ArgumentNullException>("data", () => new AppendedDataWriter(null!));
        Assert.Throws<ArgumentNullException>("module", () => new AppendedDataWriter(new StaticDataWriter()).Write(null!, []));
        Assert.Throws<ArgumentNullException>("payload", () => new ModulePieces().Section(1, null!));
    }
}
