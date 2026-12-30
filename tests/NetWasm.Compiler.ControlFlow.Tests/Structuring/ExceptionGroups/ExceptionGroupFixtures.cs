// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// A method of ten blocks of one instruction each, block n at offset n, the last a return, and groups over it.
internal static class ExceptionGroupFixtures
{
    internal const int MethodEnd = 10;

    internal static ControlFlowStructuringState State(params int[] unreachable) => State([], unreachable);

    // The same blocks with edges between them.
    internal static ControlFlowStructuringState State((int From, int To)[] flow, params int[] unreachable)
    {
        ImmutableArray<CilInstruction> instructions = [.. Enumerable.Range(0, MethodEnd).Select(offset => new CilInstruction(
            offset, offset + 1, offset == MethodEnd - 1 ? CilOperation.Return : CilOperation.Nop, new CilOperand.None()))];
        var method = new MethodDefinitionModel(new EntityKey(default, 1), new EntityKey(default, 2), "Method", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        ImmutableArray<BasicBlock> blocks = [.. instructions.Select((instruction, index) => new BasicBlock(index, index, [instruction]))];
        var edges = blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<int>.Empty);
        var successors = blocks.ToImmutableDictionary(block => block.Index,
            block => flow.Where(edge => edge.From == block.Index).Select(edge => edge.To).ToImmutableArray());
        var predecessors = blocks.ToImmutableDictionary(block => block.Index,
            block => flow.Where(edge => edge.To == block.Index).Select(edge => edge.From).ToImmutableArray());
        return new(new ValidatedControlFlowGraph(
            new ControlFlowGraph(new CilMethodBody(method, 0, [], instructions), blocks, successors, predecessors, edges, edges,
                [.. blocks.Select(block => block.Index).Except(unreachable)]),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    // A try and a handler of one instruction right after it, or where the test puts it.
    internal static CilExceptionRegion Finally(int start, int length, int? handler = null, int handlerLength = 1) =>
        new(CilExceptionRegionKind.Finally, start, length, handler ?? start + length, handlerLength, null, null);

    internal static CilExceptionRegion Filter(int start, int length, int filter, int handler, int handlerLength = 1) =>
        new(CilExceptionRegionKind.Filter, start, length, handler, handlerLength, null, filter);

    internal static ExceptionGroupSource Group(CilExceptionRegion region, params CilExceptionRegion[] more) =>
        new(region.TryOffset, region.TryLength, [region, .. more]);

    internal static ExceptionScope Protected(ExceptionGroupSource parent) =>
        new(ExceptionScopeKind.Protected, -1, parent.TryOffset, parent.TryEnd);

    // A top-level group and the groups nested in it, in try order, each in the scope given.
    internal static ExceptionGroupTree Tree(ExceptionGroupSource parent, params (ExceptionGroupSource Child, ExceptionScope Scope)[] children)
    {
        var childGroups = children.Select(child => child.Child).ToArray();
        return new(
            [parent, .. childGroups],
            [parent],
            childGroups.ToDictionary(child => child, _ => Array.Empty<ExceptionGroupSource>())
                .Append(new(parent, childGroups)).ToDictionary(),
            children.ToDictionary(child => child.Child, child => new ExceptionGroupPlacement(parent, child.Scope)));
    }

    internal static ExceptionGroupInputs Inputs(ExceptionGroupTree tree, ControlFlowStructuringState? state = null,
        IReadOnlySet<ExceptionGroupSource>? oneRange = null, params (ExceptionGroupSource Group, int[] Targets)[] leaves) =>
        new(state ?? State(), tree, oneRange ?? new HashSet<ExceptionGroupSource>(),
            leaves.ToDictionary(leave => leave.Group, leave => leave.Targets), MethodEnd);

    // The draft built for a group, told apart by its try's offset.
    internal static StructuredExceptionGroupDraft DraftOf(ExceptionGroupSource group) =>
        new(group.TryOffset, group.TryLength, [], [], []);

    internal static Dictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> Drafts(params ExceptionGroupSource[] groups) =>
        groups.ToDictionary(group => group, DraftOf);

    // Code by a number: a branch to that block.
    internal static StructuredSequenceDraft Code(int number) => new([new StructuredLabelBranchDraft(number)]);

    internal static LoopRegion Loop(int header, int exit, params int[] body) =>
        new(header, header, header, exit, exit, [header], [header, .. body], []);
}
