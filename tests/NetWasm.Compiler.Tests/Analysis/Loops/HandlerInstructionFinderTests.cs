// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Whether each instruction lies in a handler or a filter. Instructions sit at the offsets given; a region's offsets need
// not fall on an instruction, and its handler covers the instructions from the first at or after its start to the last
// before its end.
public sealed class HandlerInstructionFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    [Fact]
    public void ABodyWithoutRegionsHasNoHandlerInstruction() =>
        Assert.Equal([false, false, false], new HandlerInstructionFinder().Find(Body([0, 1, 2])));

    // The try at 0..2, its catch at 2..4: only the handler's instructions.
    [Fact]
    public void ACatchHandlersInstructionsAreInIt() =>
        Assert.Equal([false, false, true, true, false],
            new HandlerInstructionFinder().Find(Body([0, 1, 2, 3, 4], Region(CilExceptionRegionKind.Catch, 2, 2))));

    // A filter's instructions count from the filter on, through its handler.
    [Fact]
    public void AFilterCountsFromItsFilterThroughItsHandler() =>
        Assert.Equal([false, true, true, true, true, false],
            new HandlerInstructionFinder().Find(Body([0, 1, 2, 3, 4, 5], Region(CilExceptionRegionKind.Filter, 3, 2, filter: 1))));

    // Offsets 0, 2, 5, 7 and 9: a handler from 3 to 8 holds the instructions at 5 and 7.
    [Fact]
    public void ARegionsOffsetsNeedNotFallOnAnInstruction() =>
        Assert.Equal([false, false, true, true, false],
            new HandlerInstructionFinder().Find(Body([0, 2, 5, 7, 9], Region(CilExceptionRegionKind.Finally, 3, 5))));

    // A handler inside another stays marked after the inner one ends; one ending with the body ends past the last.
    [Fact]
    public void NestedHandlersAndOneEndingWithTheBodyAreMarked() =>
        Assert.Equal([false, true, true, true, true],
            new HandlerInstructionFinder().Find(Body([0, 1, 2, 3, 4],
                Region(CilExceptionRegionKind.Catch, 1, 4), Region(CilExceptionRegionKind.Finally, 2, 1))));

    [Fact]
    public void AMissingBodyFails() => Assert.Throws<ArgumentNullException>(() => new HandlerInstructionFinder().Find(null!));

    private static CilExceptionRegion Region(CilExceptionRegionKind kind, int handler, int length, int? filter = null) =>
        new(kind, 0, 1, handler, length, null, filter);

    private static CilMethodBody Body(int[] offsets, params CilExceptionRegion[] regions)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "F", true,
            MethodSignatureModel.Create(CliValueKind.Void), 0);
        return new(method, 1, [], [.. offsets.Select(static offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))])
        {
            ExceptionRegions = [.. regions],
        };
    }
}
