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

public sealed class UnframedRootDeciderTests
{
    private static bool Decide(int block, RootSourceKind kind, int index, bool constructor = false)
    {
        RootSource[] source = [new(kind, index)];
        var point = new SafepointRootMap(10, constructor ? [] : [.. source], constructor ? [.. source] : []);
        var facts = Facts(Method(Sequence(), Block(1, Return())), [], layout: Layout(locals: new() { [0] = 0 }));
        facts = facts with { Rooted = new([point], new Dictionary<int, StructuredBlockId> { [10] = Id(1) }, Set(1)) };
        return new UnframedRootDecider().Decide(facts, Set(block));
    }

    [Theory]
    [InlineData(RootSourceKind.Local, 0, false)]
    [InlineData(RootSourceKind.ManagedAddressLocal, 0, false)]
    [InlineData(RootSourceKind.StackStorageAnchor, 0, false)]
    [InlineData(RootSourceKind.Local, 1, true)]
    [InlineData(RootSourceKind.Argument, 0, true)]
    [InlineData(RootSourceKind.EvaluationStack, 0, true)]
    public void AnUnframedSafepointCannotPublishStorageTheFrameHolds(RootSourceKind kind, int index, bool allowed)
    {
        Assert.Equal(allowed, Decide(1, kind, index));
        Assert.Equal(allowed, Decide(1, kind, index, constructor: true));
    }

    [Fact]
    public void SafepointsOfFramedBlocksAreNotAsked() => Assert.True(Decide(2, RootSourceKind.Local, 0));
}
