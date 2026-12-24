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

public sealed class StraightTailDeciderTests
{
    private static bool Decide(StructuredRegion[] tail, params StructuredBlockDefinition[] blocks) =>
        new StraightTailDecider().Decide(Method(Sequence(), blocks), [.. tail]);

    [Fact]
    public void BlocksThatRunIntoEachOtherAndEndTheMethodAreATail()
    {
        Assert.True(Decide([Code(1), Code(2), Code(3)], Block(1, Flow(2)), Block(2, Jump(3)), Block(3, Return())));
        Assert.True(Decide([Code(1)], Block(1, Throw())));
    }

    [Fact]
    public void NothingElseIsATail()
    {
        Assert.False(Decide([Sequence(Code(1))], Block(1, Return())));
        Assert.False(Decide([Code(1)], Block(1, Return()) with { EntryStack = [CliValueKind.I4] }));
        Assert.False(Decide([Code(1), Code(2)], Block(1, Flow(3)), Block(2, Return())));
        Assert.False(Decide([Code(1), Code(2)], Block(1, Flow(null)), Block(2, Return())));
        Assert.False(Decide([Code(1), Code(2)], Block(1, Jump(3)), Block(2, Return())));
        Assert.False(Decide([Code(1), Code(2)], Block(1, Return()), Block(2, Return())));
        Assert.False(Decide([Code(1)], Block(1, Flow(2))));
        Assert.False(Decide([Code(1)], Block(1, new StructuredTerminalExit(I(10, CilOperation.EndFinally)))));
    }
}
