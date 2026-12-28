// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Loops.SpanLengths;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// Local 1 has the length behind the reference in local 0.
public sealed class UncertainReadCheckerTests
{
    private static readonly Check Own = new(3, Arg(End));

    [Fact]
    public void AnUncertainReadIsCheckedAgainstItsSpansLength()
    {
        var checkedBody = Check([Own], Item(0), Item(2), Item(0));

        Assert.NotNull(checkedBody);
        Assert.Equal([Own, new(0, Local(1)), new(2, Local(1))], checkedBody.Checks);
    }

    [Fact]
    public void ACheckTheLoopMakesIsNotRepeated()
    {
        Check[] checks = [new(0, Local(1) with { Offset = 7 }), new(1, Local(2)), new(2, Local(1))];

        Assert.Equal([.. checks, new(1, Local(1))], Check(checks, Item(0), Item(1), Item(2))!.Checks);
    }

    [Fact]
    public void AReadOfUnknownLengthIsNone() => Assert.Null(Check([Own], Item(0), Item(0) with { Array = Arg(0) }));

    [Fact]
    public void ABodyWithoutUncertainReadsStays() => Assert.Equal([Own], Check([Own])!.Checks);

    private static GuardedBody? Check(Check[] checks, params Element[] uncertain) =>
        new UncertainReadChecker().Check(new GuardedBody(null, [], [], [], [.. checks], CliValueKind.I4, 0, []) { Uncertain = uncertain }, new Lengths());

    private static Element Item(int offset) => new(Local(0), offset, I4, Span: new(I(CilOperation.Call), null));

    private sealed class Lengths : ISpanLengths
    {
        public CilInstruction? Of(Element element) => element.Array.Operation == CilOperation.LoadLocal ? Local(1) : null;
    }
}
