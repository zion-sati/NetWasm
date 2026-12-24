// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

// Methods of numbered blocks, the regions that name them and the values the placement's parts pass each other.
internal static class TerminalFrameFixture
{
    public static StructuredBlockId Id(int id) => new(id);

    public static StructuredBlockOccurrence Owner(int id) => new(new(id), StructuredBlockRole.Owner);

    public static StructuredCode Code(int id) => new(Owner(id));

    public static StructuredSequence Sequence(params StructuredRegion[] regions) => new([.. regions]);

    public static StructuredIf If(int condition, StructuredSequence whenTrue, StructuredSequence whenFalse) =>
        new(Owner(condition), whenTrue, whenFalse);

    public static StructuredBlockDefinition Block(int id, StructuredBlockExit exit, params CilInstruction[] instructions) =>
        new(new(id), id * 10, [.. instructions], [], exit) { EndOffset = id * 10 + 9 };

    public static StructuredBlockExit Flow(int? next) => new StructuredFallthroughExit(next is { } id ? new StructuredBlockId(id) : null);

    public static StructuredBlockExit Jump(int target) => new StructuredBranchExit(900, new(target));

    public static StructuredBlockExit Return(int offset = 990) => new StructuredTerminalExit(I(offset, CilOperation.Return));

    public static StructuredBlockExit Throw() => new StructuredTerminalExit(I(991, CilOperation.Throw));

    public static StructuredBlockExit Condition(int offset) =>
        new StructuredConditionalExit(new(offset, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(1), new(2));

    public static StructuredMethod Method(StructuredSequence body, params StructuredBlockDefinition[] blocks) =>
        Method(body, [], blocks);

    public static StructuredMethod Method(StructuredSequence body, CliTypeIdentity[] locals,
        params StructuredBlockDefinition[] blocks)
    {
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(new(definition, null, 2, [.. locals.Select(local => local.StackKind)], [.. locals],
                [.. blocks.SelectMany(block => block.Instructions)]),
            new(0), blocks.ToImmutableDictionary(block => block.Id), body, [], [], []);
    }

    public static ValueFrameLayout Layout(int size = 16, ImmutableHashSet<int>? scalars = null,
        Dictionary<int, int>? locals = null, Dictionary<int, int>? arguments = null, Dictionary<int, int>? temporaries = null) =>
        new(size, (locals ?? []).ToImmutableDictionary(), (arguments ?? []).ToImmutableDictionary(),
            (temporaries ?? []).ToImmutableDictionary(), scalars ?? []);

    public static MethodRootMap Roots(int slots = 0, params SafepointRootMap[] points) => new(EntryKey,
        Enumerable.Range(0, slots).ToImmutableDictionary(index => new RootSource(RootSourceKind.Argument, index), index => index),
        points.ToImmutableDictionary(point => point.IlOffset));

    public static SafepointRootMap Point(int offset, params RootSource[] roots) => new(offset, [.. roots], []);

    public static IReadOnlySet<StructuredBlockId> Set(params int[] ids) => ids.Select(Id).ToHashSet();

    public static string Show(IEnumerable<StructuredBlockId> ids) => string.Join(",", ids.Select(id => id.Value).Order());

    public static string Show(StructuredSequence sequence) =>
        string.Join(",", sequence.Regions.Cast<StructuredCode>().Select(code => code.Occurrence.Block.Value));

    public static TerminalFrameFacts Facts(StructuredMethod method, IReadOnlySet<StructuredBlockId>[] regions,
        int[]? required = null, int[]? rooted = null, ValueFrameLayout? layout = null, MethodRootMap? roots = null,
        bool copyTails = true) =>
        new(method, layout ?? Layout(), roots ?? Roots(), [.. regions], Set(required ?? []),
            new([], new Dictionary<int, StructuredBlockId>(), Set(rooted ?? [])), copyTails);
}
