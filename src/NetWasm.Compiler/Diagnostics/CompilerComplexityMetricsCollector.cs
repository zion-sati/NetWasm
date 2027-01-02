// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.ControlFlow;
using Structured = NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

using NetWasm.Extensions.Logging;
namespace NetWasm.Compiler.Diagnostics;

internal sealed class CompilerComplexityMetricsCollector(
    ILogger<CompilerComplexityMetricsCollector> logger,
    IStructuredBlockOwnershipAnalyzer blockOwnershipAnalyzer) :
    ICompilerComplexityMetricsCollector
{
    private readonly ILogger<CompilerComplexityMetricsCollector> _logger =
        logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IStructuredBlockOwnershipAnalyzer _blockOwnershipAnalyzer =
        blockOwnershipAnalyzer ??
        throw new ArgumentNullException(nameof(blockOwnershipAnalyzer));


    private static readonly Action<ILogger, string, int, string, Exception?> LogBlockOwnershipVisit =
        LoggerMessage.Define<string, int, string>(
            LogLevel.Trace,
            new EventId(4102, nameof(LogBlockOwnershipVisit)),
            "Structured block ownership {EmissionIdentity} block {BlockIndex} at {Path}.");

    private static readonly Action<ILogger, string, int, string, string, Exception?> LogDuplicateBlockOwnership =
        LoggerMessage.Define<string, int, string, string>(
            LogLevel.Warning,
            new EventId(4103, nameof(LogDuplicateBlockOwnership)),
            "Structured block ownership conflict {EmissionIdentity} block {BlockIndex}: first {FirstPath}, duplicate {DuplicatePath}.");
    public CompilerComplexityReport Collect(
        ISymbolFormatter symbols,
        ReachableProgram program,
        WasmMethodLoweringResult lowering,
        ImmutableArray<WasmManagedMethodEmissionMetric> emissions)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(lowering);
        if (emissions.IsDefault)
        {
            throw new ArgumentException(
                "managed method emission metrics must be initialized",
                nameof(emissions));
        }

        var emissionsByIdentity = emissions.ToImmutableDictionary(
            emission => emission.Identity,
            StringComparer.Ordinal);
        // Each method is measured on its own, on all cores. One whose body this compile did not read keeps the last
        // compile's code, which was measured when it was compiled.
        var ordinary = program.Methods.Where(static pair => pair.Value.WasRead).ToArray();
        var constructed = program.ConstructedMethods
            .Where(static pair => pair.Value.WasRead)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToArray();
        var methods = OrderedParallel.Map(ordinary.Length + constructed.Length, index => index < ordinary.Length
                ? Analyze(
                    ordinary[index].Key.ToString(),
                    DisplayIdentity(symbols, ordinary[index].Value.Method.Definition),
                    ordinary[index].Value,
                    lowering.Methods[ordinary[index].Key],
                    emissionsByIdentity,
                    _blockOwnershipAnalyzer,
                    _logger)
                : Analyze(
                    constructed[index - ordinary.Length].Key,
                    constructed[index - ordinary.Length].Key,
                    constructed[index - ordinary.Length].Value,
                    lowering.ConstructedMethods[constructed[index - ordinary.Length].Key],
                    emissionsByIdentity,
                    _blockOwnershipAnalyzer,
                    _logger))
            .OrderBy(metric => metric.Identity, StringComparer.Ordinal)
            .ToImmutableArray();
        return new(
            methods,
            methods.Sum(metric => metric.CilInstructionCount),
            methods.Sum(metric => metric.OriginalBlockCount),
            methods.Sum(metric => metric.CfgEdgeCount),
            methods.Sum(metric => metric.WasmInstructionCount),
            methods.Sum(metric => metric.WasmBodyBytes));
    }

    // A runtime-async method's lowered body, which the compiler provides beside its entry under the same name, is
    // reported apart from the entry.
    private static string DisplayIdentity(ISymbolFormatter symbols, MethodDefinitionModel definition) =>
        definition.RuntimeAsyncBodyOf is null ? symbols.Format(definition) : symbols.Format(definition) + " (runtime async body)";

    private static CompilerMethodComplexityMetric Analyze(
        string emissionIdentity,
        string displayIdentity,
        ManagedMethodBody method,
        Structured.StructuredMethod structured,
        ImmutableDictionary<string, WasmManagedMethodEmissionMetric> emissions,
        IStructuredBlockOwnershipAnalyzer blockOwnershipAnalyzer,
        ILogger<CompilerComplexityMetricsCollector> diagnosticLogger)
    {
        if (!emissions.TryGetValue(emissionIdentity, out var emission))
        {
            throw new InvalidOperationException(
                $"managed method emission metrics are missing for '{emissionIdentity}'");
        }

        // A visit's path is spelled out only for a message that is logged.
        var traces = diagnosticLogger.IsEnabled(LogLevel.Trace);
        var warns = diagnosticLogger.IsEnabled(LogLevel.Warning);
        if (traces || warns)
        {
            foreach (var visit in blockOwnershipAnalyzer.Analyze(structured))
            {
                if (visit.FirstPlace is null)
                {
                    if (traces)
                    {
                        LogBlockOwnershipVisit(
                            diagnosticLogger,
                            displayIdentity,
                            visit.BlockIndex,
                            visit.Path,
                            null);
                    }
                }
                else if (warns)
                {
                    LogDuplicateBlockOwnership(
                        diagnosticLogger,
                        displayIdentity,
                        visit.BlockIndex,
                        visit.FirstPlace.ToString(),
                        visit.Path,
                        null);
                }
            }
        }

        var inventory = StructuredBlockInventory.Create(structured);
        var missing = structured.Blocks.Keys
            .Select(block => block.Value)
            .Where(index => !emission.OriginalBlockEmissionCounts.ContainsKey(index))
            .Order()
            .ToImmutableArray();
        var duplicated = emission.OriginalBlockEmissionCounts
            .Where(pair => pair.Value != 1)
            .Select(pair => pair.Key)
            .Order()
            .ToImmutableArray();

        var graph = method.ControlFlow.Graph;
        return new(
            displayIdentity,
            method.Body.Instructions.Length,
            graph.Blocks.Length,
            graph.ReachableBlocks.Count,
            graph.Successors.Values.Sum(successors => successors.Length),
            method.Body.ExceptionRegions.Length,
            method.ControlFlow.EntryStacks.Values
                .Select(stack => stack.Length)
                .DefaultIfEmpty()
                .Max(),
            structured.Blocks.Count + inventory.SyntheticBlockCount,
            inventory.SyntheticBlockCount,
            emission.OriginalBlockEmissionCounts.Values.Sum(),
            missing,
            duplicated,
            emission.WasmInstructionCount,
            emission.WasmBodyBytes,
            emission.CompileDurationTicks,
            emission.PeakObservedManagedMemoryBytes);
    }

    private sealed record StructuredBlockInventory(int SyntheticBlockCount)
    {
        public static StructuredBlockInventory Create(Structured.StructuredMethod method)
        {
            var count = new SyntheticBlockCounter(method);
            count.Walk(method.Body, default);
            return new(count.Synthetic);
        }

        // The blocks structuring adds, counted without recursion: an exception group's code is scheduled where its
        // first region is.
        private sealed class SyntheticBlockCounter(Structured.StructuredMethod method) :
            Structured.StructuredSequenceWalker<ValueTuple>
        {
            private readonly HashSet<Structured.StructuredExceptionGroupId> _groups = [];

            public int Synthetic { get; private set; }

            protected override void VisitLeaf(Structured.StructuredRegion region, ValueTuple context)
            {
                switch (region)
                {
                    case Structured.StructuredCode code:
                        if (code.Occurrence.Role != Structured.StructuredBlockRole.Owner)
                            Synthetic++;
                        break;
                    case Structured.StructuredSwitch:
                        Synthetic++;
                        break;
                    case Structured.StructuredExceptionRegion exception:
                        Synthetic++;
                        VisitGroup(exception.Group, exception.FallthroughContinuation);
                        break;
                    case Structured.StructuredLabelBranch:
                        Synthetic++;
                        break;
                    case Structured.StructuredLoopBreak or Structured.StructuredLoopContinue:
                        Synthetic++;
                        break;
                }
            }

            protected override void Enter(Structured.StructuredRegion region, ValueTuple context)
            {
                switch (region)
                {
                    case Structured.StructuredDispatcher dispatcher:
                        Synthetic += 1 + dispatcher.Exits.Length +
                            dispatcher.Blocks.Count(block =>
                                block.Occurrence.Role != Structured.StructuredBlockRole.Owner);
                        break;
                    default:
                        Synthetic++;
                        break;
                }
            }

            private void VisitGroup(
                Structured.StructuredExceptionGroupId groupId,
                Structured.StructuredContinuationId? fallthrough)
            {
                if (!_groups.Add(groupId))
                {
                    return;
                }
                var group = method.ExceptionGroups[groupId];
                Synthetic++;
                foreach (var part in group.ProtectedParts)
                {
                    if (part is Structured.StructuredExceptionCode code)
                    {
                        Schedule(code.Body, default);
                    }
                    else if (part is Structured.StructuredNestedExceptionGroup nested)
                    {
                        Schedule(() => VisitGroup(nested.Group, null));
                    }
                }
                foreach (var clause in group.Clauses)
                {
                    if (clause.FilterBody is not null)
                    {
                        Schedule(clause.FilterBody, default);
                    }
                    Schedule(clause.HandlerBody, default);
                }
                for (var index = 0; index < group.NormalContinuations.Length; index++)
                {
                    if (group.NormalContinuations[index].Id != fallthrough)
                    {
                        Schedule(group.NormalContinuations[index].Body, default);
                    }
                }
            }
        }
    }
}
