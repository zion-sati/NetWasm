// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Structured = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Diagnostics;

internal sealed class StructuredBlockOwnershipAnalyzer : IStructuredBlockOwnershipAnalyzer
{
    public ImmutableArray<StructuredBlockOwnershipVisit> Analyze(Structured.StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);

        var visits = ImmutableArray.CreateBuilder<StructuredBlockOwnershipVisit>();
        var firstPaths = new Dictionary<Structured.StructuredBlockId, StructuredBlockOwnershipPath>();
        var groups = new HashSet<Structured.StructuredExceptionGroupId>();
        // The walk holds the structured code's nesting in a heap stack (HeapRecursion), each sequence and group an
        // iterator that yields the walks it needs.
        new Structured.HeapRecursion<ValueTuple>().Run(
            VisitSequence(method.Body, StructuredBlockOwnershipPath.Root("Body")));
        return visits.ToImmutable();

        void Record(Structured.StructuredBlockOccurrence occurrence, StructuredBlockOwnershipPath path)
        {
            if (occurrence.Role != Structured.StructuredBlockRole.Owner)
                return;
            firstPaths.TryGetValue(occurrence.Block, out var firstPath);
            visits.Add(new StructuredBlockOwnershipVisit(occurrence.Block.Value, path, firstPath));
            firstPaths.TryAdd(occurrence.Block, path);
        }

        IEnumerable<Structured.HeapCall<ValueTuple>> VisitSequence(
            Structured.StructuredSequence sequence,
            StructuredBlockOwnershipPath path)
        {
            for (var index = 0; index < sequence.Regions.Length; index++)
            {
                var region = sequence.Regions[index];
                var regionPath = path.At("Regions", index);
                switch (region)
                {
                    case Structured.StructuredCode code:
                        Record(code.Occurrence, regionPath);
                        break;
                    case Structured.StructuredLoopBreak:
                    case Structured.StructuredLoopContinue:
                    case Structured.StructuredDispatcherContinue:
                        break;
                    case Structured.StructuredLabelBranch:
                        break;
                    case Structured.StructuredLabeledBlock labeled:
                        yield return Structured.HeapCall.Call(VisitSequence(labeled.Body, regionPath.Member("Body")));
                        break;
                    case Structured.StructuredLabeledLoop labeled:
                        yield return Structured.HeapCall.Call(VisitSequence(labeled.Body, regionPath.Member("Body")));
                        break;
                    case Structured.StructuredSwitch table:
                        Record(table.Head, regionPath.Member("Head"));
                        foreach (var block in table.Chain)
                        {
                            Record(block, regionPath.Member("Chain"));
                        }
                        break;
                    case Structured.StructuredIf branch:
                        Record(branch.Condition, regionPath.Member("Condition"));
                        yield return Structured.HeapCall.Call(VisitSequence(branch.WhenTrue, regionPath.Member("WhenTrue")));
                        yield return Structured.HeapCall.Call(VisitSequence(branch.WhenFalse, regionPath.Member("WhenFalse")));
                        break;
                    case Structured.StructuredLoop loop:
                        if (loop.Condition is { } condition)
                        {
                            Record(condition, regionPath.Member("Condition"));
                        }
                        yield return Structured.HeapCall.Call(VisitSequence(loop.Body, regionPath.Member("Body")));
                        yield return Structured.HeapCall.Call(VisitSequence(loop.ContinueBody, regionPath.Member("ContinueBody")));
                        yield return Structured.HeapCall.Call(VisitSequence(loop.ExitBody, regionPath.Member("ExitBody")));
                        break;
                    case Structured.StructuredPostTestLoop loop:
                        yield return Structured.HeapCall.Call(VisitSequence(loop.Body, regionPath.Member("Body")));
                        Record(loop.Condition, regionPath.Member("Condition"));
                        yield return Structured.HeapCall.Call(VisitSequence(loop.ContinueBody, regionPath.Member("ContinueBody")));
                        yield return Structured.HeapCall.Call(VisitSequence(loop.ExitBody, regionPath.Member("ExitBody")));
                        break;
                    case Structured.StructuredExceptionRegion exception:
                        yield return Structured.HeapCall.Call(VisitGroup(exception.Group, regionPath.Member("Group")));
                        break;
                    case Structured.StructuredDispatcher dispatcher:
                        for (var blockIndex = 0; blockIndex < dispatcher.Blocks.Length; blockIndex++)
                        {
                            Record(
                                dispatcher.Blocks[blockIndex].Occurrence,
                                regionPath.At("Blocks", blockIndex));
                        }

                        for (var exitIndex = 0; exitIndex < dispatcher.Exits.Length; exitIndex++)
                        {
                            yield return Structured.HeapCall.Call(VisitSequence(
                                dispatcher.Exits[exitIndex].Body,
                                regionPath.At("Exits", exitIndex).Member("Body")));
                        }

                        break;
                    default:
                        throw new InvalidOperationException(
                            $"Unsupported structured region {region.GetType().FullName}.");
                }
            }

            yield return Structured.HeapCall.Return(default(ValueTuple));
        }

        IEnumerable<Structured.HeapCall<ValueTuple>> VisitGroup(
            Structured.StructuredExceptionGroupId groupId,
            StructuredBlockOwnershipPath path)
        {
            if (!groups.Add(groupId))
            {
                yield return Structured.HeapCall.Return(default(ValueTuple));
                yield break;
            }
            var group = method.ExceptionGroups[groupId];

            for (var index = 0; index < group.ProtectedParts.Length; index++)
            {
                var part = group.ProtectedParts[index];
                var partPath = path.At("ProtectedParts", index);
                switch (part)
                {
                    case Structured.StructuredExceptionCode code:
                        yield return Structured.HeapCall.Call(VisitSequence(code.Body, partPath.Member("Body")));
                        break;
                    case Structured.StructuredNestedExceptionGroup nested:
                        yield return Structured.HeapCall.Call(VisitGroup(nested.Group, partPath.Member("Group")));
                        break;
                    default:
                        throw new InvalidOperationException(
                            $"Unsupported structured exception part {part.GetType().FullName}.");
                }
            }

            for (var index = 0; index < group.Clauses.Length; index++)
            {
                var clause = group.Clauses[index];
                var clausePath = path.At("Clauses", index);
                yield return Structured.HeapCall.Call(VisitSequence(clause.HandlerBody, clausePath.Member("HandlerBody")));
                if (clause.FilterBody is not null)
                {
                    yield return Structured.HeapCall.Call(VisitSequence(clause.FilterBody, clausePath.Member("FilterBody")));
                }
            }

            for (var index = 0; index < group.NormalContinuations.Length; index++)
            {
                yield return Structured.HeapCall.Call(VisitSequence(
                    group.NormalContinuations[index].Body,
                    path.At("NormalContinuations", index).Member("Body")));
            }

            yield return Structured.HeapCall.Return(default(ValueTuple));
        }
    }
}
