// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

public sealed class LocalAllocationPlacementValidatorTests
{
    // One instruction an offset, with a localloc at the given one.
    private static CilMethodBody Allocating(int at, params CilExceptionRegion[] regions)
    {
        var body = Nops(12, regions);
        return body with
        {
            Instructions = [.. body.Instructions.Select(instruction => instruction.Offset == at
                ? instruction with { Operation = CilOperation.LocalAllocate }
                : instruction)],
        };
    }

    private static void Validate(CilMethodBody body) => new LocalAllocationPlacementValidator().Validate(
        body, new ExceptionZoneIndexer(new ExceptionZoneLister(), new NestedZoneBuilder(), new ZoneSetBuilder()).Index(body));

    private static void Rejects(CilMethodBody body, int offset)
    {
        AssertDiagnostic(() => Validate(body), "localloc appears within an exception filter or handler");
        var diagnostic = Assert.Throws<CompilerException>(() => Validate(body)).Diagnostic;
        Assert.Equal((body.Method.Name, offset), (diagnostic.Method, diagnostic.IlOffset));
    }

    // try [2, 4), filter [4, 6), handler [6, 8).
    private static readonly CilExceptionRegion Filtered = Region(CilExceptionRegionKind.Filter, 2, 2, 6, 2, 4);

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void RejectsAnAllocationInAFilterAndInItsHandler(int at) => Rejects(Allocating(at, Filtered), at);

    [Theory]
    [InlineData(CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void RejectsAnAllocationInAHandlerAndInATryInsideIt(CilExceptionRegionKind kind)
    {
        // try [0, 2), handler [2, 10), which holds a try [4, 6) with its catch [6, 8).
        var outer = Region(kind, 0, 2, 2, 8);
        var inner = Region(CilExceptionRegionKind.Catch, 4, 2, 6, 2);

        foreach (var at in Enumerable.Range(2, 8)) Rejects(Allocating(at, inner, outer), at);
    }

    [Theory]
    [InlineData(CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Filter)]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void AcceptsAnAllocationBeforeInAndAfterATry(CilExceptionRegionKind kind)
    {
        // try [2, 4), handler to 8: the instruction at 8 is the first after it.
        var region = kind == CilExceptionRegionKind.Filter ? Filtered : Region(kind, 2, 2, 4, 4);

        foreach (var at in (int[])[0, 1, 2, 3, 8, 9]) Validate(Allocating(at, region));
    }

    [Fact]
    public void AcceptsAnAllocationInATryInsideATry() => Validate(Allocating(3,
        Region(CilExceptionRegionKind.Catch, 2, 2, 4, 2), Region(CilExceptionRegionKind.Finally, 0, 8, 8, 2)));

    [Fact]
    public void AcceptsOtherInstructionsInAFilterAndAHandler() => Validate(Allocating(-1, Filtered));
}
