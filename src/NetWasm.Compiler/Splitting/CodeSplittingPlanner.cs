// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Splitting;

internal interface ICodeSplittingPlanner
{
    // Which methods move into which piece, given each piece's roots.
    CodeSplittingPartition Plan(
        MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program,
        CodeSplittingApi api, ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots);
}

/// <summary>
/// Decides which methods move into which lazily loaded piece (docs/code-splitting.md). Each
/// <c>LazyModule.LoadAsync("name", () => ...)</c> call names a piece and the lambda that is its root. The program is
/// compiled once, as one closed world; then, for each piece, the bodies it emits are followed again with that piece's
/// lambdas replaced: what they reach can run before the piece loads (<see cref="IBeforeLoadAnalyzer"/>). A
/// method the whole program reaches that the analysis without piece P does not, and that every other piece's analysis
/// does, runs only once P has loaded, so it moves to P (<see cref="IPieceMethodPlacer"/>). Everything else that runs stays
/// in the main module: what two pieces share, what runs before any piece, and what the program's roots (exports, the entry
/// point, module initializers, code the runtime or host calls) are.
/// </summary>
internal sealed class CodeSplittingPlanner(
    IBeforeLoadAnalyzer beforeLoad,
    ISettledProgramReader settledPrograms,
    IPieceMethodPlacer placer,
    IMethodInstanceResolverFactory methodInstances,
    ISymbolFormatterFactory symbols,
    ILargeStackWorkRunner threads,
    ILogger<CodeSplittingPlanner> logger) : ICodeSplittingPlanner
{
    // How many pieces' analyses run side by side, at most (memory, not processors, is the limit).
    private const int MaxSideBySideAnalyses = 4;

    private static readonly Action<ILogger, string, Exception?> LogEmptyPiece =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.CodeSplitting, "NW1022"),
            "Lazily loaded piece '{Piece}' is empty: the main module or another piece reaches all of its code, so it " +
            "stays in the main module.");

    private static readonly Action<ILogger, string, Exception?> LogNoLoader =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId((int)DiagnosticCode.CodeSplitting, "NW1022"),
            "Lazily loaded piece '{Piece}' stays in the main module: nothing in the program loads a piece (no call " +
            "reaches LazyModule.LoadAsync or PreloadAsync).");

    public CodeSplittingPartition Plan(
        MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program,
        CodeSplittingApi api, ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>> roots)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(roots);
        var methods = api.Methods;
        var library = api.Library;
        var notLoaded = api.NotLoaded;
        var unknown = api.Unknown;
        var formatter = symbols.Create(metadata);
        // A piece loads only through LazyModuleHost.LoadFromHostAsync, whose reach keeps NotLoaded (LazyPieceStopRecorder):
        // a program that reaches neither can load no piece, so its split calls run their bodies from the main module, as
        // they do without code splitting.
        if (!program.Methods.ContainsKey(notLoaded))
        {
            foreach (var piece in roots.Keys)
            {
                if (logger.IsEnabled(LogLevel.Warning)) LogNoLoader(logger, piece, null);
            }
            return new CodeSplittingPartition([], notLoaded);
        }
        var unknownInstance = methodInstances.Create(metadata).ResolveMethodInstance(
            unknown.Assembly, unknown.MetadataToken, formatter.Format(methods[unknown]), 0);
        // The program compiled, so a failure only a piece's analysis meets is the compiler's, not the program's.
        // The analyses are independent, so they run side by side; each keeps only the keys it reached. A piece the
        // analysis fails on is reported in piece order; any other exception is a compiler bug and surfaces as it is
        // (ILargeStackWorkRunner rethrows it).
        // The last analysis replaces no lambda: what it does not reach never runs. One piece needs none: its own analysis
        // already leaves such code to the piece.
        var analyses = roots.Select(root =>
            (Failure: $"lazily loaded piece '{root.Key}' could not be analyzed on its own: ", Lambdas: root.Value.ToHashSet())).ToList();
        if (roots.Count > 1) analyses.Add(("the program could not be analyzed with every piece: ", []));
        var settled = settledPrograms.Read(program);
        var reached = new MethodsBeforeLoad[analyses.Count];
        var failures = new ExceptionDispatchInfo?[analyses.Count];
        var next = -1;
        void Analyze()
        {
            for (var index = Interlocked.Increment(ref next); index < analyses.Count;
                 index = Interlocked.Increment(ref next))
            {
                var (failure, lambdas) = analyses[index];
                try
                {
                    reached[index] = beforeLoad.Analyze(metadata, preparation, settled, lambdas, unknownInstance);
                }
                catch (CompilerException exception)
                {
                    failures[index] = ExceptionDispatchInfo.Capture(Invariant(failure + exception.Diagnostic.Message, exception));
                }
            }
        }
        // One piece, or a host without threads (which reports one processor), analyzes on the calling thread. Each
        // analysis holds its own whole-program reach, so at most MaxSideBySideAnalyses run at once: at 50 pieces, one
        // per processor (16) peaked at seven times the memory of one at a time.
        var workers = Math.Min(analyses.Count, Math.Min(Environment.ProcessorCount, MaxSideBySideAnalyses));
        if (workers <= 1)
            Analyze();
        else
            threads.Run(workers, _ => Analyze());
        foreach (var failure in failures) failure?.Throw();
        var before = new Dictionary<string, MethodsBeforeLoad>(StringComparer.Ordinal);
        foreach (var (piece, reach) in roots.Keys.Zip(reached)) before[piece] = reach;

        var plans = placer.Place(program, library, roots, before, reached[^1]);
        foreach (var plan in plans)
        {
            if (plan.Methods.IsEmpty && plan.ConstructedMethods.IsEmpty && logger.IsEnabled(LogLevel.Warning))
                LogEmptyPiece(logger, plan.Name, null);
        }
        return new CodeSplittingPartition(plans, notLoaded);
    }

    private static CompilerException Invariant(string message, Exception? inner = null) =>
        new(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "code splitting: " + message), inner);
}
