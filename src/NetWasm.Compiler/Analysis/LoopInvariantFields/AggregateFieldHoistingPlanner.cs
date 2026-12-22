// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

internal sealed class AggregateFieldHoistingPlanner(
    IControlFlowGraphBuilderFactory graphBuilders,
    IControlFlowGraphAnalyzerFactory graphAnalyzers,
    IAggregateFieldUseReader uses,
    ILoopPreheaderReader preheaders,
    ILoopStableLocalDecider stableLocals,
    LoopInvariantFieldHoistingPolicy policy) : IAggregateFieldHoistingPlanner
{
    private readonly IControlFlowGraphBuilderFactory _graphBuilders = graphBuilders ??
        throw new ArgumentNullException(nameof(graphBuilders));
    private readonly IControlFlowGraphAnalyzerFactory _graphAnalyzers = graphAnalyzers ??
        throw new ArgumentNullException(nameof(graphAnalyzers));
    private readonly IAggregateFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly ILoopPreheaderReader _preheaders = preheaders ??
        throw new ArgumentNullException(nameof(preheaders));
    private readonly ILoopStableLocalDecider _stableLocals = stableLocals ??
        throw new ArgumentNullException(nameof(stableLocals));
    private readonly LoopInvariantFieldHoistingPolicy _policy = policy switch
    {
        LoopInvariantFieldHoistingPolicy.Disabled or
        LoopInvariantFieldHoistingPolicy.Conservative or
        LoopInvariantFieldHoistingPolicy.NullChecks => policy,
        _ => throw new ArgumentOutOfRangeException(nameof(policy)),
    };

    public AggregateFieldHoistingPlan Plan(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (_policy == LoopInvariantFieldHoistingPolicy.Disabled ||
            !body.ExceptionRegions.IsEmpty ||
            body.Instructions.IsEmpty)
        {
            return AggregateFieldHoistingPlan.Empty;
        }

        var graph = _graphBuilders.Create().Build(body);
        var analysis = _graphAnalyzers.Create().Analyze(
            graph,
            graph.Entry.Index,
            graph.ReachableBlocks);
        if (analysis.NaturalLoops.IsEmpty)
        {
            return AggregateFieldHoistingPlan.Empty;
        }

        var blockByOffset = graph.Blocks
            .SelectMany(block => block.Instructions.Select(instruction =>
                new KeyValuePair<int, int>(instruction.Offset, block.Index)))
            .ToImmutableDictionary();
        var fieldUses = _uses.Read(graph);
        var sites = new LocalStoreSites(ReadStores(body), blockByOffset, analysis.Dominators);
        var claimedOffsets = new HashSet<int>();
        var hoists = ImmutableArray.CreateBuilder<AggregateFieldHoist>();

        foreach (var loop in analysis.NaturalLoops
                     .OrderBy(loop => loop.Count)
                     .ThenBy(loop => loop.Min()))
        {
            if (_preheaders.Read(graph, loop) is not { } preheader)
            {
                continue;
            }

            var candidates = fieldUses.Uses
                .Where(pair =>
                    loop.Contains(blockByOffset[pair.Key]) &&
                    !claimedOffsets.Contains(pair.Key) &&
                    !claimedOffsets.Contains(pair.Value.Projection.Instruction.Offset))
                .Select(pair => new ProjectionOccurrence(
                    pair.Key,
                    pair.Value.Projection.Instruction.Offset,
                    pair.Value.Local,
                    pair.Value.Projection))
                .GroupBy(occurrence => new ProjectionKey(
                    occurrence.SourceLocalIndex,
                    occurrence.Projection.Field.Definition.Key,
                    occurrence.Projection.Field.DeclaringType.CanonicalName))
                .OrderBy(group => group.Key.SourceLocalIndex)
                .ThenBy(group => group.Key.FieldKey.MetadataToken)
                .ThenBy(group => group.Key.DeclaringType, StringComparer.Ordinal)
                .ToArray();

            foreach (var candidateGroup in candidates)
            {
                var occurrences = candidateGroup.OrderBy(value => value.AddressOffset).ToArray();
                var localIndex = candidateGroup.Key.SourceLocalIndex;
                if (fieldUses.OtherwiseAddressed.Contains(localIndex) ||
                    !_stableLocals.IsStable(localIndex, sites, loop, preheader))
                {
                    continue;
                }

                var first = occurrences[0];
                var cachedLocalIndex = checked(body.LocalSignatureTypes.Length + hoists.Count);
                hoists.Add(new AggregateFieldHoist(
                    preheader.Terminator.Offset,
                    localIndex,
                    cachedLocalIndex,
                    first.Projection.Field.FieldType,
                    body.Instructions.Single(instruction =>
                        instruction.Offset == first.AddressOffset),
                    first.Projection.Instruction,
                    [.. occurrences.Select(value => value.AddressOffset)],
                    [.. occurrences.Select(value => value.ProjectionOffset)]));
                foreach (var occurrence in occurrences)
                {
                    claimedOffsets.Add(occurrence.AddressOffset);
                    claimedOffsets.Add(occurrence.ProjectionOffset);
                }
            }
        }

        return hoists.Count == 0
            ? AggregateFieldHoistingPlan.Empty
            : new AggregateFieldHoistingPlan(hoists.ToImmutable());
    }

    private static ImmutableDictionary<int, ImmutableArray<CilInstruction>> ReadStores(
        CilMethodBody body) => body.Instructions
        .Where(instruction => instruction.Operation == CilOperation.StoreLocal)
        .GroupBy(instruction => ((CilOperand.Index)instruction.Operand).Value)
        .ToImmutableDictionary(
            group => group.Key,
            group => group.ToImmutableArray());

    private readonly record struct ProjectionOccurrence(
        int AddressOffset,
        int ProjectionOffset,
        int SourceLocalIndex,
        FieldProjection Projection);

    private readonly record struct ProjectionKey(
        int SourceLocalIndex,
        EntityKey FieldKey,
        string DeclaringType);
}
