// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;
using static SoleAllocatedTypeFixtures;

// A GetType compared with typeof(U) right after it: the type is popped and the comparison becomes its constant answer.
public sealed class TypeComparisonFolderTests
{
    private static readonly CliTypeIdentity Exact = Named("Exact");
    private static readonly CliTypeIdentity Other = Named("Other");

    private readonly TypeComparisonFolder _folder = new();

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ComparingWithTheNamedTypeOrAnotherIsItsConstant(bool same, int answer)
    {
        var instructions = Plain(CilOperation.CompareEqual, same ? Exact : Other);

        var rewritten = Fold(instructions, []);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.GetObjectType, CilOperation.Pop, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Return],
            rewritten.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(answer), rewritten[4].Operand);
        Assert.Equal(new CilOperand.None(), rewritten[2].Operand);
        Assert.Equal(new CilOperand.None(), rewritten[3].Operand);
    }

    // An inlined Type equality compares through two temporaries, each stored and read only there; its stores and loads go.
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ComparingThroughTwoTemporariesIsTheConstantTooAndTheirAccessesAreGone(bool same, int answer)
    {
        var instructions = Temporaries(0, 1, 1, 0, same ? Exact : Other, tail: []);

        var rewritten = Fold(instructions, []);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.GetObjectType, CilOperation.Pop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop,
             CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Return],
            rewritten.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(answer), rewritten[8].Operand);
    }

    [Fact]
    public void AnythingBeforeTheGetTypeAndAfterTheComparisonIsLeftAlone()
    {
        var instructions = Plain(CilOperation.CompareEqual, Exact);

        var rewritten = Fold(instructions, []);

        Assert.Equal(instructions[0], rewritten[0]);
        Assert.Equal(instructions[1], rewritten[1]);
        Assert.Equal(instructions[5], rewritten[5]);
    }

    [Fact]
    public void ABodyEndingBeforeTheComparisonCanBeNoComparison()
    {
        var instructions = Instructions(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Exact)),
            Instruction(3, CilOperation.MaterializeType));

        Assert.Equal(instructions.ToArray(), Fold(instructions, []));
    }

    [Theory]
    [InlineData("not a type token")]
    [InlineData("a token with no type")]
    [InlineData("not a materialization")]
    [InlineData("an open type")]
    [InlineData("no comparison")]
    public void AnythingButATypeComparedWithATypeIsLeftAlone(string shape)
    {
        var instructions = Instructions(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            shape switch
            {
                "not a type token" => Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                "a token with no type" => Instruction(2, CilOperation.LoadTypeToken),
                "an open type" => Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(CliTypeIdentity.GenericParameter(false, 0))),
                _ => Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Exact)),
            },
            shape == "not a materialization" ? Instruction(3, CilOperation.Nop) : Instruction(3, CilOperation.MaterializeType),
            shape == "no comparison" ? Instruction(4, CilOperation.Pop) : Instruction(4, CilOperation.CompareEqual),
            Instruction(5, CilOperation.Return));

        Assert.Equal(instructions.ToArray(), Fold(instructions, []));
    }

    // The temporaries' pattern needs its exact shape; anything else is no comparison, so nothing is folded.
    [Theory]
    [InlineData("truncated")]
    [InlineData("second is no store")]
    [InlineData("first read is no load")]
    [InlineData("second read is no load")]
    [InlineData("one temporary")]
    [InlineData("reads crossed")]
    [InlineData("first read of another")]
    [InlineData("first read elsewhere too")]
    [InlineData("second read elsewhere too")]
    public void ATemporariesPatternOfAnyOtherShapeIsLeftAlone(string shape)
    {
        var instructions = shape switch
        {
            "truncated" => Instructions(
                Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(1, CilOperation.GetObjectType),
                Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Exact)),
                Instruction(3, CilOperation.MaterializeType),
                Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
                Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(1)),
                Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(1)),
                Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(0))),
            "second is no store" => Temporaries(0, 1, 1, 0, Exact, tail: [], replace: (5, CilOperation.Nop)),
            "first read is no load" => Temporaries(0, 1, 1, 0, Exact, tail: [], replace: (6, CilOperation.Nop)),
            "second read is no load" => Temporaries(0, 1, 1, 0, Exact, tail: [], replace: (7, CilOperation.Nop)),
            "one temporary" => Temporaries(0, 0, 0, 0, Exact, tail: []),
            "reads crossed" => Temporaries(0, 1, 0, 1, Exact, tail: []),
            "first read of another" => Temporaries(0, 1, 1, 2, Exact, tail: []),
            "first read elsewhere too" => Temporaries(0, 1, 1, 0, Exact, tail: [Instruction(10, CilOperation.LoadLocal, new CilOperand.Index(0))]),
            _ => Temporaries(0, 1, 1, 0, Exact, tail: [Instruction(10, CilOperation.LoadLocal, new CilOperand.Index(1))]),
        };

        Assert.Equal(instructions.ToArray(), Fold(instructions, []));
    }

    // A branch into the instructions the fold removes would reach a different stack, so it stops the fold; one before or after does not.
    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(0, true)]
    [InlineData(5, true)]
    public void ABranchIntoTheComparedInstructionsStopsTheFold(int target, bool folded)
    {
        var instructions = Plain(CilOperation.CompareEqual, Exact);

        var rewritten = Fold(instructions, [target]);

        Assert.Equal(folded, rewritten[4].Operation == CilOperation.LoadInt32);
        if (!folded) Assert.Equal(instructions.ToArray(), rewritten);
    }

    [Fact]
    public void ABranchIntoTheTemporariesStopsTheFold()
    {
        var instructions = Temporaries(0, 1, 1, 0, Exact, tail: []);

        Assert.Equal(instructions.ToArray(), Fold(instructions, [6]));
    }

    private CilInstruction[] Fold(ImmutableArray<CilInstruction> instructions, HashSet<int> targets)
    {
        var rewritten = instructions.ToBuilder();

        _folder.Fold(instructions, rewritten, 1, Exact, targets);

        return rewritten.ToArray();
    }

    // `ldarg; getType; ldtoken other; materialize; <comparison>; ret`.
    private static ImmutableArray<CilInstruction> Plain(CilOperation comparison, CliTypeIdentity other) => Instructions(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        Instruction(1, CilOperation.GetObjectType),
        Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(other)),
        Instruction(3, CilOperation.MaterializeType),
        Instruction(4, comparison),
        Instruction(5, CilOperation.Return));

    // `ldarg; getType; ldtoken other; materialize; stloc a; stloc b; ldloc c; ldloc d; ceq; ret`, then the tail.
    private static ImmutableArray<CilInstruction> Temporaries(
        int a, int b, int c, int d, CliTypeIdentity other, CilInstruction[] tail, (int At, CilOperation Operation)? replace = null)
    {
        var instructions = new List<CilInstruction>
        {
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(other)),
            Instruction(3, CilOperation.MaterializeType),
            Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(a)),
            Instruction(5, CilOperation.StoreLocal, new CilOperand.Index(b)),
            Instruction(6, CilOperation.LoadLocal, new CilOperand.Index(c)),
            Instruction(7, CilOperation.LoadLocal, new CilOperand.Index(d)),
            Instruction(8, CilOperation.CompareEqual),
            Instruction(9, CilOperation.Return),
        };
        if (replace is var (at, operation)) instructions[at] = Instruction(at, operation);
        instructions.AddRange(tail);
        return [.. instructions];
    }
}
