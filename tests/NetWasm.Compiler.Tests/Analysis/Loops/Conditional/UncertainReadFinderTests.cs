// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

public sealed class UncertainReadFinderTests
{
    private static readonly Element First = new(Arg(0), 0, I4, Span: new(I(CilOperation.Call), null));

    // Every iteration reads p[i], through the reference in argument 0.
    [Theory]
    [InlineData("the same element", true)]
    [InlineData("the same element in a sum", true)]
    [InlineData("an array's element", true)]
    [InlineData("no element", true)]
    [InlineData("the next element", false)]
    [InlineData("another reference's", false)]
    [InlineData("a local's instead of an argument's", false)]
    [InlineData("another type", false)]
    [InlineData("the next element in a sum", false)]
    public void WhatEveryIterationReadsIsCertain(string reads, bool certain)
    {
        var read = new Element(Arg(4), 3, I4);
        ElementwiseNode rest = reads switch
        {
            "the same element" => First with { Span = new(I(CilOperation.Call), null) },
            "the same element in a sum" => new Binary(CilOperation.Add, new Linear(0, 1), First),
            "an array's element" => read,
            "no element" => new Linear(1, 0),
            "the next element" or "the next element in a sum" => read = First with { Offset = 1 },
            "another reference's" => read = First with { Array = Arg(1) },
            "a local's instead of an argument's" => read = First with { Array = Local(0) },
            _ => read = First with { Type = I8 },
        };
        if (reads == "the next element in a sum") rest = new Binary(CilOperation.Add, First, read);

        var found = new UncertainReadFinder().Find([new Linear(0, 5), new Unary(CilOperation.Negate, First)], [new Linear(0, 1), rest], early: false);

        Assert.Equal(certain ? [] : [read], found);
    }

    // The iterations behind the one a loop leaves by never run.
    [Fact]
    public void NoReadIsCertainInALoopThatMayEndEarly()
    {
        var (next, array) = (First with { Offset = 1 }, new Element(Arg(4), 0, I4));

        Assert.Equal([First, next], new UncertainReadFinder().Find([First, array], [new Unary(CilOperation.Negate, next)], early: true));
        Assert.Empty(new UncertainReadFinder().Find([array], [array], early: true));
    }
}
