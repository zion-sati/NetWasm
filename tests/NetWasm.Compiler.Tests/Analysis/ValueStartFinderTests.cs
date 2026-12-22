// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The finder over in-memory instruction runs: where the one value ending at an instruction starts.
public sealed class ValueStartFinderTests
{
    private static readonly ValueStartFinder Finder = new(new Effects());

    [Theory]
    // ldc 1
    [InlineData("a leaf", 0, 0)]
    // ldc 1; ldc 2; add
    [InlineData("a sum", 2, 0)]
    // ldc 1; nop; ldc 2; nop; add
    [InlineData("a sum around nops", 4, 0)]
    public void FindsTheFirstInstructionOfTheValue(string shape, int end, int start) =>
        Assert.True(Finder.Find(Code(shape), end, 0) == start, shape);

    [Theory]
    // ldc 1; ldc 2; call (unknown)
    [InlineData("an unknown effect", 2)]
    // ldc 1; dup
    [InlineData("a push of two", 1)]
    // ldc 1; ldc 2; add, read from head 1
    [InlineData("a value from before head", 2)]
    public void HasNoStartWhereTheEffectsDoNotSay(string shape, int end) =>
        Assert.True(Finder.Find(Code(shape), end, shape == "a value from before head" ? 1 : 0) is null, shape);

    [Fact]
    public void RequiresTheStackEffects() => Assert.Throws<ArgumentNullException>(() => new ValueStartFinder(null!));

    private static ImmutableArray<CilInstruction> Code(string shape) => shape switch
    {
        "a leaf" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Build(),
        "a sum around nops" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 2)
            .Op(CilOperation.Nop).Op(CilOperation.Add).Build(),
        "an unknown effect" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Call).Build(),
        "a push of two" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.Duplicate).Build(),
        _ => new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Add).Build(),
    };

    // A call's effect is unknown; dup pops one and pushes two.
    private sealed class Effects : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) => instruction.Operation switch
        {
            CilOperation.Call => null,
            CilOperation.Duplicate => (1, 2),
            CilOperation.Add => (2, 1),
            _ => (0, 1),
        };
    }
}
