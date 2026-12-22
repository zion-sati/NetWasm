// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static ExceptionGroupShapes;

public sealed class ExceptionGroupCodeReaderTests
{
    private readonly IExceptionGroupCodeReader _reader = Assert.IsAssignableFrom<IExceptionGroupCodeReader>(new ExceptionGroupCodeReader());

    [Fact]
    public void AGroupWithNoCodeHasNoWork()
    {
        Assert.Empty(_reader.Read(Group(0, [])));
    }

    [Fact]
    public void TheCodeComesProtectedPartsThenClausesThenContinuationsThenTheDispatcher()
    {
        var nested = new StructuredExceptionGroupId(1);
        var protectedCode = new StructuredSequence([]);
        var handler = new StructuredSequence([]);
        var filter = new StructuredSequence([]);
        var catchHandler = new StructuredSequence([]);
        var continuation = new StructuredSequence([]);
        var dispatcher = new StructuredDispatcher(null, [], []);
        var group = Group(
            0,
            [new StructuredNestedExceptionGroup(nested), new UnrelatedPart(), new StructuredExceptionCode(protectedCode)],
            [Clause(CilExceptionRegionKind.Filter, handler, filter), Clause(CilExceptionRegionKind.Catch, catchHandler, null)],
            [new StructuredExceptionContinuation(new StructuredContinuationId(0), 0, new StructuredBlockId(0), continuation)],
            dispatcher);

        var work = _reader.Read(group);

        Assert.Equal(7, work.Count);
        Assert.Equal(ExceptionGroupWork.OfGroup(nested), work[0]);
        Assert.Same(protectedCode, work[1].Sequence);
        Assert.Same(handler, work[2].Sequence);
        Assert.Same(filter, work[3].Sequence);
        Assert.Same(catchHandler, work[4].Sequence);
        Assert.Same(continuation, work[5].Sequence);
        Assert.Same(dispatcher, Assert.Single(work[6].Sequence!.Regions));
    }
}
