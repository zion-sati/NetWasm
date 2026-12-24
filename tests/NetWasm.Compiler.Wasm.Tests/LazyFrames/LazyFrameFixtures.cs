// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.LazyFrames;

// The methods and root maps the lazy root frame's tests plan.
internal static class LazyFrameFixtures
{
    public static readonly RootSource Root = new(RootSourceKind.Local, 0);

    public static (StructuredMethod Method, StructuredLoop Loop) Looping()
    {
        var blocks = ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
            .Add(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(Condition(0), new(1), new(4))))
            .Add(new(1), Block(1, 1, [I(1, CilOperation.LoadInt32)], new StructuredConditionalExit(Condition(1), new(2), new(3))))
            .Add(new(2), Block(2, 2, [I(2, CilOperation.Call)], new StructuredBranchExit(5, new(1))))
            .Add(new(3), Block(3, 3, [I(3, CilOperation.Nop)], new StructuredTerminalExit(I(10, CilOperation.Return))))
            .Add(new(4), Block(4, 4, [I(4, CilOperation.Nop)], new StructuredTerminalExit(I(11, CilOperation.Return))));
        var loop = new StructuredLoop(Occurrence(1), true, new StructuredSequence([new StructuredCode(Occurrence(2))]),
            StructuredSequence.Empty, StructuredSequence.Empty);
        return (Branching() with { Blocks = blocks, Body = Within(loop) }, loop);
    }

    // Entry 0's arms: the regions given then block 3, or block 4.
    public static StructuredSequence Within(params StructuredRegion[] regions) =>
        new([new StructuredIf(Occurrence(0), new StructuredSequence([.. regions, new StructuredCode(Occurrence(3))]),
            new StructuredSequence([new StructuredCode(Occurrence(4))]))]);

    public static StructuredBlockOccurrence Occurrence(int id) => new(new(id), StructuredBlockRole.Owner);

    public static StructuredCondition Condition(int offset) =>
        new(offset, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null);

    // Block 0 -> 1 (publishes, returns) or 2 (returns); the publishing block's instruction offsets as given.
    public static StructuredMethod Branching(StructuredBlockExit? publishingExit = null)
    {
        var condition = new StructuredCondition(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null);
        var blocks = ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
            .Add(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(condition, new(1), new(2))))
            .Add(new(1), Block(1, 1, [I(1, CilOperation.Call)], publishingExit ?? new StructuredTerminalExit(I(10, CilOperation.Return))))
            .Add(new(2), Block(2, 2, [I(2, CilOperation.Nop)], new StructuredTerminalExit(I(11, CilOperation.Return))));
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(new(definition, null, 1, [], [], []), new(0), blocks, StructuredSequence.Empty, [], [], []);
    }

    public static StructuredBlockDefinition Block(int id, int start, ImmutableArray<CilInstruction> instructions,
        StructuredBlockExit exit) => new(new(id), start, instructions, [], exit) { EndOffset = start + instructions.Length };

    public static StructuredExceptionGroup Group(int id, StructuredBlockId handler) =>
        new(new(id), null, 0, 3, [], [
            new StructuredExceptionClause(CilExceptionRegionKind.Catch, 5, 1, TypeKey, null, StructuredSequence.Empty, null)
            {
                HandlerBlock = handler,
            },
        ], [], null, null)
        { ProtectedBlocks = [new(0), new(1), new(2)] };

    public sealed class Fallbacks(ImmutableHashSet<int> offsets) : IFallbackPublicationClassifier
    {
        public ImmutableHashSet<int> Classify(StructuredMethod method, MethodEmissionContext context) => offsets;
    }

    // A frame of one slot and a live root at each safepoint offset given; an allocation there bumps inline when
    // conditionalAllocations holds.
    public static MethodEmissionContext Context(bool conditionalAllocations, params int[] publishedAt) =>
        CreateMethodEmissionContext() with
        {
            ConditionalAllocationRoots = conditionalAllocations,
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(Root, 0),
                publishedAt.ToImmutableDictionary(offset => offset, offset => new SafepointRootMap(offset, [Root], []))),
        };

    // A frame of one slot and a live root at the safepoint offset given.
    public static MethodEmissionContext Context(int publishedAt) => CreateMethodEmissionContext() with
    {
        RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(Root, 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(publishedAt, new(publishedAt, [Root], []))),
    };
}
