// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class HandlerInstructionMarkerTests
{
    private readonly HandlerInstructionMarker _marker = new();

    [Fact]
    public void MarksTheInstructionsOfHandlersAndFilters()
    {
        var body = Body(Steps(8),
            Region(CilExceptionRegionKind.Finally, 0, 1, 1, 2),
            Region(CilExceptionRegionKind.Filter, 3, 1, 5, 1, filter: 4));

        Assert.Equal([false, true, true, false, true, true, false, false], _marker.Mark(body));
    }

    [Fact]
    public void MarksAHandlerThatEndsTheBody() =>
        Assert.Equal([false, true],
            _marker.Mark(Body(Steps(2), Region(CilExceptionRegionKind.Fault, 0, 1, 1, 1))));

    // The validator names such a region.
    [Fact]
    public void SkipsARegionThatDoesNotStartAndEndAtInstructions()
    {
        var body = Body(Steps(2), Region(CilExceptionRegionKind.Fault, 0, 1, 1, 9),
            Region(CilExceptionRegionKind.Fault, 0, 1, 9, 1));

        Assert.Equal([false, false], _marker.Mark(body));
    }

    [Fact]
    public void MarksNothingInABodyWithNoInstructions() => Assert.Empty(_marker.Mark(Body(Steps(0))));

    private static ImmutableArray<CilInstruction> Steps(int count) => [.. Enumerable.Range(0, count)
        .Select(offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))];
}
