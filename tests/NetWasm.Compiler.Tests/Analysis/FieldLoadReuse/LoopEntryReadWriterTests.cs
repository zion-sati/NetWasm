// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class LoopEntryReadWriterTests
{
    private readonly LoopEntryReadWriter _writer = new();

    [Fact]
    public void ACopyGoesAheadOfTheLoopAndDropsWhatItReads()
    {
        // Two loops, one that reads a slot's field and one that reads a static.
        var body = Body(new CilBuilder().Op(CilOperation.Nop)
            .Label("first").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X)).Branch(CilOperation.BranchIfTrue, "first")
            .Label("second").Op(CilOperation.LoadStaticField, On(S)).Branch(CilOperation.BranchIfTrue, "second").Return());
        var plan = new FieldLoadPlan(body,
            new Dictionary<int, FieldLoadRead> { [2] = new(Key(First, X), Integer), [4] = new(Key(null, S), Integer) },
            new Dictionary<int, FieldLoadKey>(), new HashSet<int>());

        var written = _writer.Write(plan, new Dictionary<int, int> { [4] = 4, [1] = 2 });

        Assert.Equal([CilOperation.Nop, CilOperation.LoadLocal, CilOperation.LoadField, CilOperation.Pop,
            CilOperation.LoadLocal, CilOperation.LoadField, CilOperation.BranchIfTrue,
            CilOperation.LoadStaticField, CilOperation.Pop, CilOperation.LoadStaticField, CilOperation.BranchIfTrue, CilOperation.Return],
            written.Body.Instructions.Select(static instruction => instruction.Operation));
        // A copy that finds no object throws at the line of the read.
        Assert.Equal([1, 2], written.Body.Instructions[1..3].Select(static instruction => instruction.LineOffset));
        Assert.Equal(4, written.Body.Instructions[7].LineOffset);
        // Each loop's branch goes past the copy, to where the loop starts now.
        Assert.Equal(4, Landing(written.Body, 6));
        Assert.Equal(9, Landing(written.Body, 10));
        Assert.Equal([(1, 5), (4, 9)], written.Reads.Select(static read => (read.Key, read.Value)).Order());
        Assert.Equal(body.MaxStack, written.Body.MaxStack);
    }

    [Fact]
    public void ItTakesAPlanAndReads()
    {
        var plan = new FieldLoadPlan(Body(new CilBuilder().Return()), new Dictionary<int, FieldLoadRead>(),
            new Dictionary<int, FieldLoadKey>(), new HashSet<int>());

        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, new Dictionary<int, int>()));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(plan, null!));
    }

    private static int Landing(CilMethodBody body, int branch)
    {
        var target = ((CilOperand.BranchTarget)body.Instructions[branch].Operand).Offset;
        return Enumerable.Range(0, body.Instructions.Length).Single(index => body.Instructions[index].Offset == target);
    }
}
