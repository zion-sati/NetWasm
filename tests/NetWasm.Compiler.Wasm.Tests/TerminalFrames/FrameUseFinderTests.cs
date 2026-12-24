// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class FrameUseFinderTests
{
    private static string? Find(ValueFrameLayout layout, params CilInstruction[] instructions)
    {
        var method = Method(Sequence(), Block(1, Return(), instructions), Block(2, Return()));
        return new FrameUseFinder().Find(method, layout, Set(1, 2)) is { } required ? Show(required) : null;
    }

    private static CilInstruction At(CilOperation operation, int index) => I(10, operation, new CilOperand.Index(index));

    [Theory]
    [InlineData(CilOperation.LoadLocal, false, "1")]
    [InlineData(CilOperation.StoreLocal, false, "1")]
    [InlineData(CilOperation.LoadLocalAddress, false, "1")]
    [InlineData(CilOperation.LoadLocal, true, "")]
    [InlineData(CilOperation.StoreLocal, true, "")]
    [InlineData(CilOperation.LoadLocalAddress, true, "1")]
    public void ABlockThatUsesAFramedLocalNeedsTheFrame(CilOperation operation, bool scalar, string expected) =>
        Assert.Equal(expected, Find(Layout(scalars: scalar ? [0] : [], locals: new() { [0] = 0 }), At(operation, 0)));

    [Fact]
    public void OtherInstructionsAndLocalsNeedNoFrame() =>
        Assert.Equal("", Find(Layout(locals: new() { [0] = 0 }), At(CilOperation.LoadLocal, 1), I(11, CilOperation.Pop)));

    [Fact]
    public void ABlockThatAddressesAFramedArgumentNeedsTheFrame()
    {
        Assert.Equal("1", Find(Layout(arguments: new() { [0] = 0 }), At(CilOperation.LoadArgumentAddress, 0)));
        Assert.Equal("", Find(Layout(arguments: new() { [0] = 0 }), At(CilOperation.LoadArgumentAddress, 1)));
        Assert.Equal("", Find(Layout(), At(CilOperation.LoadArgumentAddress, 0)));
    }

    [Fact]
    public void ABlockWithATemporaryNeedsTheFrameAndEveryTemporaryMustShow()
    {
        Assert.Equal("1", Find(Layout(temporaries: new() { [10] = 0 }), I(10, CilOperation.Nop)));
        Assert.Null(Find(Layout(temporaries: new() { [10] = 0, [99] = 8 }), I(10, CilOperation.Nop)));
    }

    [Fact]
    public void DynamicStackStorageKeepsTheFrame() => Assert.Null(Find(Layout(), I(10, CilOperation.LocalAllocate)));
}
