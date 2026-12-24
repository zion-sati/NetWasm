// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class RangeSlotPlannerTests
{
    private sealed class Untracked(params int[] slots) : IUntrackedSlotFinder
    {
        public IReadOnlySet<int> Find(CilMethodBody body, int arguments) => slots.ToHashSet();
    }

    [Fact]
    public void GivesEachSlotTheValuesItsTypeHolds()
    {
        var body = Body(
            [IntType, Primitive("u4"), LongType, Primitive("u8", CliValueKind.I8), Primitive("i1"), Primitive("u1")],
            [Primitive("bool"), Primitive("i2"), Primitive("u2"), Primitive("char"), DoubleType, IntType],
            Code(CilOperation.Return));

        var plan = new RangeSlotPlanner(new Untracked(11)).Plan(Graph(body))!;

        Assert.Equal(6, plan.Arguments);
        Assert.Equal(
            "[-2147483648,2147483647] [-2147483648,2147483647] [-9223372036854775808,9223372036854775807] " +
            "[-9223372036854775808,9223372036854775807] [-128,127] [0,255] [0,255] [-32768,32767] [0,65535] [0,65535] ? ?",
            Show(plan.Bounds));
    }

    [Fact]
    public void AnInstanceMethodsReceiverIsAnUnfollowedFirstSlot()
    {
        var body = Body([IntType], [], true, [], Code(CilOperation.Return));

        var plan = new RangeSlotPlanner(new Untracked()).Plan(Graph(body))!;

        Assert.Equal(2, plan.Arguments);
        Assert.Equal("? [-2147483648,2147483647]", Show(plan.Bounds));
    }

    [Fact]
    public void TakesAnInstantiatedMethodsOwnSignature()
    {
        var body = Body([IntType], [], Code(CilOperation.Return));
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [LongType]);

        var plan = new RangeSlotPlanner(new Untracked()).Plan(
            Graph(body with { MethodInstance = new(body.Method, IntType, [], signature) }))!;

        Assert.Equal("[-9223372036854775808,9223372036854775807]", Show(plan.Bounds));
    }

    [Theory]
    [InlineData(2048, true)]
    [InlineData(2049, false)]
    public void LeavesAMethodWithTooManySlotRangesAlone(int blocks, bool followed)
    {
        // 8192 slots: 2048 blocks reach the limit exactly, one more passes it.
        var locals = Enumerable.Repeat(IntType, 8192).ToArray();
        var code = Enumerable.Range(1, blocks - 1).Select(next => Jump(CilOperation.Branch, next))
            .Append(Code(CilOperation.Return)).ToArray();

        var plan = new RangeSlotPlanner(new Untracked()).Plan(Graph(Body([], locals, code)));

        Assert.Equal(followed, plan is not null);
    }

    [Fact]
    public void RejectsAMissingFinder() => Assert.Throws<ArgumentNullException>(() => new RangeSlotPlanner(null!));
}
