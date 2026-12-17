// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Tests;

public sealed class StructuredBlockOwnershipAnalyzerTests
{
    // A place is a node after its parent's, spelled out when its path is read: the walk over code nested level after
    // level allocates a node a place, not a path as long as the place is deep, so four times the depth costs about four
    // times the memory, not sixteen.
    [Fact]
    public void AnalyzeSpellsOutOnlyThePathsThatAreRead()
    {
        var analyzer = new StructuredBlockOwnershipAnalyzer();
        var shallow = NestedConditions(1_000);
        var deep = NestedConditions(4_000);
        AllocatedBy(() => analyzer.Analyze(shallow));

        var shallowBytes = AllocatedBy(() => analyzer.Analyze(shallow));
        var deepBytes = AllocatedBy(() => analyzer.Analyze(deep));

        Assert.True(deepBytes < shallowBytes * 8, $"1,000 levels: {shallowBytes} bytes; 4,000 levels: {deepBytes} bytes.");
        var visits = analyzer.Analyze(NestedConditions(3));
        Assert.Equal(
            [
                "Body.Regions[0].Condition",
                "Body.Regions[0].WhenTrue.Regions[0].Condition",
                "Body.Regions[0].WhenTrue.Regions[0].WhenTrue.Regions[0].Condition",
            ],
            visits.Select(visit => visit.Path));
        Assert.Equal([null, visits[0].Path, visits[0].Path], visits.Select(visit => visit.FirstPath));
    }

    // A path is spelled from the nearest place already spelled: a place read after its parent extends the parent's text.
    [Fact]
    public void APathIsSpelledFromTheNearestPlaceAlreadySpelled()
    {
        var body = StructuredBlockOwnershipPath.Root("Body");
        var region = body.At("Regions", 2);

        Assert.Equal("Body.Regions[2]", region.ToString());
        Assert.Equal("Body.Regions[2].WhenTrue.Regions[0]", region.Member("WhenTrue").At("Regions", 0).ToString());
        Assert.Equal("Body", body.ToString());
    }

    // A switch's head and the blocks of its decoded cases are its own blocks.
    [Fact]
    public void AnalyzeRecordsASwitchsHeadAndChain()
    {
        var original = ValidationTestData.StructuredMethod();
        var occurrence = new StructuredBlockOccurrence(original.EntryBlock, StructuredBlockRole.Owner);
        var table = new StructuredSwitch(occurrence, [occurrence, occurrence], [original.EntryBlock], original.EntryBlock);

        var visits = new StructuredBlockOwnershipAnalyzer().Analyze(original with { Body = new([table]) });

        Assert.Equal(
            ["Body.Regions[0].Head", "Body.Regions[0].Chain", "Body.Regions[0].Chain"],
            visits.Select(visit => visit.Path));
    }

    private static StructuredMethod NestedConditions(int depth)
    {
        var original = ValidationTestData.StructuredMethod();
        var condition = new StructuredBlockOccurrence(original.EntryBlock, StructuredBlockRole.Owner);
        var body = new StructuredSequence([]);
        for (var level = 0; level < depth; level++)
        {
            body = new StructuredSequence([new StructuredIf(condition, body, new StructuredSequence([]))]);
        }
        return original with { Body = body };
    }

    private static long AllocatedBy(Action analyze)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        analyze();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public void AnalyzeTraversesEveryOwnedRegionAndSkipsSyntheticRepresentations()
    {
        var original = ValidationTestData.StructuredMethod();
        var block = original.Blocks[original.EntryBlock];
        var leaf = new StructuredSequence([
            new StructuredCode(new StructuredBlockOccurrence(
                block.Id,
                StructuredBlockRole.Owner)),
        ]);
        var nested = new StructuredExceptionGroup(
            new StructuredExceptionGroupId(1),
            new StructuredExceptionGroupId(0),
            block.StartOffset,
            block.EndOffset - block.StartOffset,
            [new StructuredExceptionCode(leaf)],
            [],
            [],
            null,
            null)
        {
            ProtectedBlocks = [block.Id],
        };
        var clause = new StructuredExceptionClause(
            CilExceptionRegionKind.Filter,
            block.StartOffset,
            block.EndOffset - block.StartOffset,
            null,
            block.StartOffset,
            leaf,
            leaf)
        {
            HandlerBlock = block.Id,
            FilterBlock = block.Id,
        };
        var group = new StructuredExceptionGroup(
            new StructuredExceptionGroupId(0),
            null,
            block.StartOffset,
            block.EndOffset - block.StartOffset,
            [
                new StructuredExceptionCode(leaf),
                new StructuredNestedExceptionGroup(nested.Id),
            ],
            [clause],
            [new StructuredExceptionContinuation(
                new StructuredContinuationId(0),
                block.StartOffset,
                block.Id,
                leaf)],
            null,
            null)
        {
            ProtectedBlocks = [block.Id],
        };
        var body = new StructuredSequence([
            new StructuredCode(new StructuredBlockOccurrence(
                block.Id,
                StructuredBlockRole.Owner)),
            new StructuredCode(new StructuredBlockOccurrence(
                block.Id,
                StructuredBlockRole.ExecutingReplica)),
            new StructuredIf(
                new StructuredBlockOccurrence(block.Id, StructuredBlockRole.Owner),
                leaf,
                StructuredSequence.Empty),
            new StructuredLoop(
                new StructuredBlockOccurrence(block.Id, StructuredBlockRole.Owner),
                true,
                leaf,
                leaf,
                leaf),
            new StructuredPostTestLoop(
                leaf,
                new StructuredBlockOccurrence(block.Id, StructuredBlockRole.Owner),
                false,
                leaf,
                leaf),
            new StructuredExceptionRegion(group.Id, null),
            new StructuredExceptionRegion(group.Id, null),
            new StructuredDispatcher(
                block.Id,
                [
                    new StructuredDispatcherBlock(
                        new StructuredBlockOccurrence(block.Id, StructuredBlockRole.Owner),
                        null,
                        null),
                    new StructuredDispatcherBlock(
                        new StructuredBlockOccurrence(block.Id, StructuredBlockRole.ExecutingReplica),
                        null,
                        null),
                ],
                [new StructuredDispatcherExit(block.Id, leaf)]),
            new StructuredLoopBreak(),
            new StructuredLoopContinue(),
            new StructuredDispatcherContinue(block.Id),
            new StructuredLabeledBlock(block.Id, leaf),
            new StructuredLabeledLoop(block.Id, new([new StructuredLabelBranch(block.Id)])),
        ]);
        var analyzer = Assert.IsAssignableFrom<IStructuredBlockOwnershipAnalyzer>(
            new StructuredBlockOwnershipAnalyzer());

        var visits = analyzer.Analyze(original with
        {
            Body = body,
            TopLevelExceptionGroups = [group.Id],
            ExceptionGroups = new Dictionary<StructuredExceptionGroupId, StructuredExceptionGroup>
            {
                [group.Id] = group,
                [nested.Id] = nested,
            }.ToImmutableDictionary(),
        });

        Assert.NotEmpty(visits);
        Assert.All(visits, visit => Assert.Equal(block.Id.Value, visit.BlockIndex));
        Assert.Null(visits[0].FirstPath);
        Assert.All(visits[1..], visit => Assert.Equal(visits[0].Path, visit.FirstPath));
        Assert.DoesNotContain(visits, visit => visit.Path.Contains("Blocks[1]", StringComparison.Ordinal));
        Assert.Contains(visits, visit => visit.Path.EndsWith(".Body.Regions[0]", StringComparison.Ordinal));
    }

    [Fact]
    public void AnalyzeRejectsNullAndUnknownStructuredShapes()
    {
        var analyzer = Assert.IsAssignableFrom<IStructuredBlockOwnershipAnalyzer>(
            new StructuredBlockOwnershipAnalyzer());

        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(null!));

        var original = ValidationTestData.StructuredMethod();
        Assert.Throws<InvalidOperationException>(() => analyzer.Analyze(
            original with
            {
                Body = new StructuredSequence([new UnsupportedStructuredRegion()]),
            }));

        var unsupportedGroup = new StructuredExceptionGroup(
            new StructuredExceptionGroupId(0),
            null,
            original.Blocks[original.EntryBlock].StartOffset,
            1,
            [new UnsupportedExceptionPart()],
            [],
            [],
            null,
            null)
        {
            ProtectedBlocks = [original.EntryBlock],
        };
        Assert.Throws<InvalidOperationException>(() => analyzer.Analyze(
            original with
            {
                Body = new StructuredSequence(
                    [new StructuredExceptionRegion(unsupportedGroup.Id, null)]),
                TopLevelExceptionGroups = [unsupportedGroup.Id],
                ExceptionGroups = new Dictionary<StructuredExceptionGroupId, StructuredExceptionGroup>
                {
                    [unsupportedGroup.Id] = unsupportedGroup,
                }.ToImmutableDictionary(),
            }));
    }

    private sealed record UnsupportedStructuredRegion : StructuredRegion;

    private sealed record UnsupportedExceptionPart : StructuredExceptionPart;
}
