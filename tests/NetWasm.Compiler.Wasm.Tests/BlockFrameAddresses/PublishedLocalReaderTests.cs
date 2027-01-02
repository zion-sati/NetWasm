// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.BlockFrameAddresses;

public sealed class PublishedLocalReaderTests
{
    private readonly PublishedLocalReader _reader = new();

    private static RootSource Field(int local, int offset = 0) => new(RootSourceKind.Local, local, offset);

    [Fact]
    public void ABlocksSafepointsPublishTheirLocals() =>
        Assert.Equal([3, 4, 5], _reader.Read(
            Block(1, Flow(2), I(10, CilOperation.Nop), I(11, CilOperation.Nop), I(12, CilOperation.Nop)),
            Roots(1, Point(10, Field(3), Field(4, 8)), Point(12) with { ConstructorCallRoots = [Field(5)] }, Point(20, Field(6)))));

    [Fact]
    public void AThrowOrAConditionThatEndsTheBlockPublishesToo()
    {
        Assert.Equal([3], _reader.Read(Block(1, Throw()), Roots(1, Point(991, Field(3)))));
        Assert.Equal([4], _reader.Read(Block(1, Condition(15)), Roots(1, Point(15, Field(4)))));
    }

    [Fact]
    public void AnArgumentOrAStackValueIsNoLocal() =>
        Assert.Empty(_reader.Read(Block(1, Flow(2), I(10, CilOperation.Nop)), Roots(1, Point(10,
            new RootSource(RootSourceKind.Argument, 3, 0), new RootSource(RootSourceKind.EvaluationStack, 3, 0)))));

    [Fact]
    public void MissingInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, Roots()));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Block(1, Flow(2)), null!));
    }
}
