// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Quotients;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Quotients;

public sealed class QuotientReuseWriterTests
{
    private static readonly CilMethodBody Body = QuotientBodies.Body([.. QuotientBodies.Apply(CilOperation.Divide),
        .. QuotientBodies.Apply(CilOperation.Remainder), .. QuotientBodies.Apply(CilOperation.Divide), QuotientBodies.Return]);

    // The second division has another key, whose quotient nothing takes.
    private static readonly QuotientCandidates Candidates = new(
        new Dictionary<int, QuotientDivision>
        {
            [2] = new(QuotientBodies.Signed, CliValueKind.I8),
            [10] = new(QuotientBodies.Signed with { Unsigned = true }, CliValueKind.I4),
        },
        new Dictionary<int, QuotientKey> { [6] = QuotientBodies.Signed });

    [Fact]
    public void TheRemainderIsComputedFromTheKeptQuotient()
    {
        var written = Write([6]);

        Assert.Equal(
        [
            (CilOperation.LoadLocal, 0), (CilOperation.LoadLocal, 1), (CilOperation.Divide, null),
            (CilOperation.StoreLocal, 2), (CilOperation.LoadLocal, 2), (CilOperation.Pop, null),
            (CilOperation.LoadLocal, 0), (CilOperation.LoadLocal, 2), (CilOperation.LoadLocal, 1),
            (CilOperation.Multiply, null), (CilOperation.Subtract, null), (CilOperation.Pop, null),
            (CilOperation.LoadLocal, 0), (CilOperation.LoadLocal, 1), (CilOperation.Divide, null), (CilOperation.Pop, null),
            (CilOperation.Return, null),
        ], written.Instructions.Select(instruction => (instruction.Operation, (instruction.Operand as CilOperand.Index)?.Value)));
        Assert.Equal(Enumerable.Range(0, 17), written.Instructions.Select(instruction => instruction.Offset));
    }

    [Fact]
    public void TheQuotientsLocalHasItsType()
    {
        var written = Write([6]);

        Assert.Equal([.. Body.Locals, CliValueKind.I8], written.Locals);
        Assert.Equal([.. Body.LocalSignatureTypes, CliTypeIdentity.FromStackKind(CliValueKind.I8)], written.LocalSignatureTypes);
        Assert.Equal(Body.MaxStack + 1, written.MaxStack);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var writer = new QuotientReuseWriter();
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, Candidates, [6]));
        Assert.Throws<ArgumentNullException>(() => writer.Write(Body, null!, [6]));
        Assert.Throws<ArgumentNullException>(() => writer.Write(Body, Candidates, null!));
    }

    private static CilMethodBody Write(IReadOnlyCollection<int> reused) => new QuotientReuseWriter().Write(Body, Candidates, reused);
}
