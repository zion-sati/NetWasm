// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A method's loop regions in emission order, each with the blocks inside it (an exit body's belong to what encloses the
// loop), the loops it lies in, and whether none of its blocks also occurs outside it; an exception region's parts stand
// where the region does.
public sealed class StructuredLoopRegionsTests
{
    [Fact]
    public void EachLoopShapeHoldsTheBlocksInsideIt()
    {
        var inner = new StructuredPostTestLoop(Sequence(new StructuredCode(Occurrence(7))), Occurrence(8), true,
            Sequence(new StructuredCode(Occurrence(9))), Sequence(new StructuredCode(Occurrence(10))));
        var outer = new StructuredLoop(Occurrence(6), true, Sequence(inner, new StructuredLoopBreak()),
            Sequence(new StructuredCode(Occurrence(11))), Sequence(new StructuredCode(Occurrence(12))));
        var dispatcher = new StructuredDispatcher(null, [new StructuredDispatcherBlock(Occurrence(15), null, null)],
            [new StructuredDispatcherExit(new(16), Sequence(new StructuredCode(Occurrence(16))))]);
        var labeled = new StructuredLabeledLoop(new(14), Sequence(new StructuredCode(Occurrence(14)), dispatcher));
        var method = Method(Sequence(
            new StructuredCode(Occurrence(0)),
            new StructuredSwitch(Occurrence(1), [Occurrence(2)], [new(4)], new(5)),
            new StructuredIf(Occurrence(3), Sequence(new StructuredCode(Occurrence(4))), Sequence(new StructuredCode(Occurrence(5)))),
            outer,
            new StructuredLabeledBlock(new(13), Sequence(labeled)),
            Sequence(new StructuredCode(Occurrence(17)))));

        var loops = StructuredLoopRegions.Collect(method);

        Assert.Equal<StructuredRegion>([outer, inner, labeled], [.. loops.Select(static loop => loop.Region)]);
        Assert.Equal([6, 7, 8, 9, 10, 11], Ids(loops[0]));
        Assert.Equal([7, 8, 9], Ids(loops[1]));
        Assert.Equal([14, 15, 16], Ids(loops[2]));
        Assert.Empty(loops[0].Enclosing);
        Assert.Equal<StructuredRegion>([outer], loops[1].Enclosing);
        Assert.Empty(loops[2].Enclosing);
        Assert.All(loops, static loop => Assert.True(loop.Exclusive));
    }

    // Group 0 stands in an unconditional loop: its protected code, nested group 1, handlers, filter, continuation and
    // continuation dispatcher are all inside the loop. Group 2 is named by no region, so it is walked outside every loop,
    // and its block 1 makes the loop not exclusive.
    [Fact]
    public void AnExceptionRegionsPartsStandWhereTheRegionDoes()
    {
        var groups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
            .Add(new(0), Group(0, [
                new StructuredExceptionCode(Sequence(new StructuredCode(Occurrence(1)))),
                new StructuredNestedExceptionGroup(new(1)),
            ], Clause(2, Sequence(new StructuredCode(Occurrence(3))))) with
            {
                NormalContinuations = [new StructuredExceptionContinuation(new(0), 4, new(4), Sequence(new StructuredCode(Occurrence(4))))],
                ContinuationDispatcher = new StructuredDispatcher(null, [new StructuredDispatcherBlock(Occurrence(5), null, null)], []),
            })
            .Add(new(1), Group(1, [new StructuredExceptionCode(Sequence(new StructuredCode(Occurrence(6))))], Clause(7, null)))
            .Add(new(2), Group(2, [new StructuredExceptionCode(Sequence(new StructuredCode(Occurrence(1))))], Clause(8, null)));
        var loop = new StructuredLoop(null, true, Sequence(new StructuredExceptionRegion(new(0), null)),
            StructuredSequence.Empty, StructuredSequence.Empty);
        var method = Method(Sequence(loop)) with { TopLevelExceptionGroups = [new(0), new(2)], ExceptionGroups = groups };

        var only = Assert.Single(StructuredLoopRegions.Collect(method));

        Assert.Equal([1, 2, 3, 4, 5, 6, 7], Ids(only));
        Assert.False(only.Exclusive);
        Assert.True(Assert.Single(StructuredLoopRegions.Collect(method with
        {
            TopLevelExceptionGroups = [new(0)],
            ExceptionGroups = groups.Remove(new(2)),
        })).Exclusive);
    }

    [Fact]
    public void RejectsAMissingMethodAndAnUndefinedGroup()
    {
        Assert.Throws<ArgumentNullException>(() => StructuredLoopRegions.Collect(null!));
        Assert.Throws<InvalidOperationException>(() => StructuredLoopRegions.Collect(
            Method(Sequence(new StructuredExceptionRegion(new(3), null)))));
    }

    private static int[] Ids(StructuredLoopRegion loop) => [.. loop.Blocks.Select(static id => id.Value).Order()];

    private static StructuredSequence Sequence(params StructuredRegion[] regions) => new([.. regions]);

    private static StructuredBlockOccurrence Occurrence(int id) => new(new(id), StructuredBlockRole.Owner);

    private static StructuredExceptionClause Clause(int handler, StructuredSequence? filter) =>
        new(CilExceptionRegionKind.Catch, handler, 1, TypeKey, filter is null ? null : handler + 1,
            Sequence(new StructuredCode(Occurrence(handler))), filter)
        {
            HandlerBlock = new(handler),
        };

    private static StructuredExceptionGroup Group(int id, ImmutableArray<StructuredExceptionPart> parts,
        StructuredExceptionClause clause) => new(new(id), null, 0, 1, parts, [clause], [], null, null);

    private static StructuredMethod Method(StructuredSequence body)
    {
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(new(definition, null, 1, [], [], []), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty, body, [], [], []);
    }
}
