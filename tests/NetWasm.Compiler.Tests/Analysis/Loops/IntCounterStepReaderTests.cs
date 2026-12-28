// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class IntCounterStepReaderTests
{
    private readonly IntCounterStepReader _reader = new();

    private static CilInstruction[] Step() =>
        [Local(CilOperation.LoadLocal, 1), Constant(1), At(0, CilOperation.Add), Local(CilOperation.StoreLocal, 1)];

    [Theory]
    [InlineData("i4", true)]
    [InlineData("u4", true)]
    [InlineData("i1", false)]
    [InlineData("u1", false)]
    [InlineData("i2", false)]
    [InlineData("u2", false)]
    [InlineData("char", false)]
    public void OnlyAnIntOrAUIntCounts(string type, bool counts) =>
        Assert.Equal(counts ? 1 : null, _reader.Read(Step(), [I8, CliTypeIdentity.Primitive(type, CliValueKind.I4)]));

    public static TheoryData<string> Others() => ["a long", "a native int", "a native uint", "an enum"];

    [Theory]
    [MemberData(nameof(Others))]
    public void ACounterOfAnotherTypeIsNone(string type) => Assert.Null(_reader.Read(Step(),
    [
        I4,
        type switch
        {
            "a long" => I8,
            "a native int" => CliTypeIdentity.FromStackKind(CliValueKind.NativeInt),
            "a native uint" => CliTypeIdentity.Primitive("nativeuint", CliValueKind.NativeInt),
            _ => EnumLike,
        },
    ]));

    [Fact]
    public void CodeAfterTheStepDoesNotMatter() =>
        Assert.Equal(1, _reader.Read([.. Step(), Local(CilOperation.LoadLocal, 0)], [I4, I4]));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AnyOtherInstructionIsNoStep(int wrong)
    {
        var code = Step();
        code[wrong] = At(0, CilOperation.Nop);

        Assert.Null(_reader.Read(code, [I4, I4]));
    }

    [Fact]
    public void AStepIsByOneFromALocalIntoItself()
    {
        ImmutableArray<CliTypeIdentity> locals = [I4, I4];

        Assert.Null(_reader.Read([.. Step()[..1], Constant(2), .. Step()[2..]], locals));
        Assert.Null(_reader.Read([Local(CilOperation.LoadLocal, 0), .. Step()[1..]], locals));
        Assert.Null(_reader.Read([.. Step()[..3], Local(CilOperation.StoreLocal, 0)], locals));
        Assert.Null(_reader.Read(Step().AsSpan(0, 3), locals));
    }
}
