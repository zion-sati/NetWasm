// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredRootGroupFinderTests
{
    private readonly StructuredRootGroupFinder _finder = new();

    [Fact]
    public void RejectsAMissingSequence() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));

    [Fact]
    public void ASequenceWithNoExceptionRegionHasNoRootGroup() =>
        Assert.Empty(_finder.Find(new([new StructuredLoopBreak(), new StructuredLoopContinue()])));

    [Fact]
    public void TheGroupsOfTheRegionsAreFoundInReadingOrder() =>
        Assert.Equal([new StructuredExceptionGroupId(3), new(1), new(2)], _finder.Find(Regions(3, 1, 2)));

    [Fact]
    public void ARegionInsideAnotherContainerIsFound()
    {
        var inner = Regions(7);
        var sequence = new StructuredSequence([
            new StructuredExceptionRegion(new(1), null),
            new StructuredLabeledBlock(new(0), new([new StructuredLabeledBlock(new(0), inner)])),
            new StructuredExceptionRegion(new(2), null),
        ]);

        Assert.Equal([new StructuredExceptionGroupId(1), new(7), new(2)], _finder.Find(sequence));
    }
}
