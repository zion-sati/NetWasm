// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using System;
using System.Linq;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class ConstrainedReadRecognizerTests
{
    private static readonly MethodInstanceModel Call = Method(Base);

    private static bool Read(int address, params (CilOperation, CilOperand?)[] steps)
    {
        var body = Body(steps);
        return new ConstrainedReadRecognizer(new Calls()).IsRead(body.Instructions, Producers(body), address);
    }

    private static (CilOperation, CilOperand?)[] Constrained(MethodInstanceModel? call = null, CliTypeIdentity? type = null) =>
    [
        (CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        (CilOperation.Constrained, new CilOperand.TypeIdentity(type ?? Base)),
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(call ?? Call)),
    ];

    [Fact]
    public void RecognizesAReferenceTypesArgumentlessCall() => Assert.True(Read(0, Constrained()));

    [Fact]
    public void RejectsOtherShapes()
    {
        Assert.False(Read(1, Constrained()));
        Assert.False(Read(0, (CilOperation.LoadLocal, new CilOperand.Index(0)), Constrained()[1], Constrained()[2]));
        Assert.False(Read(0, Constrained()[0], (CilOperation.Nop, null), Constrained()[2]));
        Assert.False(Read(0, Constrained(type: Value)));
        Assert.False(Read(0, Constrained()[0], Constrained()[1], (CilOperation.Call, new CilOperand.MethodInstance(Call))));
    }

    [Fact]
    public void RejectsACallThatIsUnresolvedStaticOrTakesArguments()
    {
        Assert.False(Read(0, Constrained()[0], Constrained()[1], (CilOperation.CallVirtual, null)));
        Assert.False(Read(0, Constrained(Method(Base, isStatic: true))));
        Assert.False(Read(0, Constrained(Method(Base, parameters: [CliValueKind.I4]))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void RejectsASequenceControlEnters(int entered) =>
        Assert.False(Read(0, [.. Constrained(), (CilOperation.Branch, new CilOperand.BranchTarget(entered))]));

    [Fact]
    public void RequiresTheCallResolver() => Assert.Throws<ArgumentNullException>(() => new ConstrainedReadRecognizer(null!));
}
