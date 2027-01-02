// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Barebones;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class ThrowsAndCallsThrowTests
{
    private static readonly ThrowsAndCallsThrow Protected = new();
    private static readonly HandlersThrowsAndCallsThrow Handlers = new();

    // A check that fails stops the program, so a division and a load throw nothing.
    [Theory]
    [InlineData(nameof(CilOperation.Call), true)]
    [InlineData(nameof(CilOperation.CallVirtual), true)]
    [InlineData(nameof(CilOperation.CallIndirect), true)]
    [InlineData(nameof(CilOperation.NewObject), true)]
    [InlineData(nameof(CilOperation.Throw), true)]
    [InlineData(nameof(CilOperation.Divide), false)]
    [InlineData(nameof(CilOperation.LoadObject), false)]
    public void OnlyAThrowAndACallThrow(string operation, bool throws)
    {
        // Offsets 0 and 2 are outside.
        var method = Method(new(1, 2, Enum.Parse<CilOperation>(operation), new CilOperand.None()));

        Assert.Equal(throws, Protected.Classify(method, Group(CilExceptionRegionKind.Finally)));
        Assert.Equal(throws, Handlers.Classify(method, Clause(CilExceptionRegionKind.Finally)));
    }

    [Fact]
    public void AThrowThatNeverRunsThrowsNothing() =>
        Assert.False(Protected.Classify(Method(new(1, 2, CilOperation.Throw, new CilOperand.NeverRuns())), Group(CilExceptionRegionKind.Finally)));

    // Its handler is code of the method that nothing else runs.
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void ATryWithAHandlerForExceptionsAloneKeepsIt(CilExceptionRegionKind kind) =>
        Assert.True(Protected.Classify(Method(I(1, CilOperation.Nop)), Group(kind)));

    [Fact]
    public void WhatIsMissingIsRefused()
    {
        Assert.Throws<ArgumentNullException>("group", () => Protected.Classify(Method(I(1, CilOperation.Nop)), null!));
        Assert.Throws<ArgumentNullException>("clause", () => Handlers.Classify(Method(I(1, CilOperation.Nop)), null!));
        Assert.Throws<ArgumentNullException>("method", () => Protected.Classify(null!, Group(CilExceptionRegionKind.Finally)));
        Assert.Throws<ArgumentNullException>("method", () => Handlers.Classify(null!, Clause(CilExceptionRegionKind.Finally)));
    }

    private static StructuredMethod Method(CilInstruction inside)
    {
        var program = new FakeProgram();
        var call = new CilInstruction(0, 1, CilOperation.Call, new CilOperand.None());
        var method = Structure(program, program.GetMethod(EntryKey), I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));
        return method with { Header = method.Header with { Instructions = [call, inside, call with { Offset = 2, NextOffset = 3 }] } };
    }

    private static StructuredExceptionClause Clause(CilExceptionRegionKind kind) =>
        ExceptionRegionEmitterTests.Clause(kind, null) with { HandlerOffset = 1, HandlerLength = 1 };

    private static StructuredExceptionGroup Group(CilExceptionRegionKind kind) => ExceptionRegionEmitterTests.Group(1, 1, [], [Clause(kind)], []);
}
