// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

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
/// compiled once, as one closed world; then, for each piece, the program is analyzed again with that piece's lambdas
/// replaced by stubs that return without running them: what that analysis reaches can run before the piece loads. A
/// method the whole program reaches that the analysis without piece P does not, and that every other piece's analysis
/// does, runs only once P has loaded, so it moves to P. Everything else stays in the main module: what two pieces
/// share, what runs before any piece, and what the program's roots (exports, the entry point, module initializers, code
/// the runtime or host calls) are.
/// </summary>
internal sealed class CodeSplittingPlanner(
    IProgramReachabilityBuilder reachability,
    IMethodInstanceResolverFactory methodInstances,
    ISymbolFormatterFactory symbols,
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
        if (unknown == default || notLoaded == default)
        {
            throw Invariant("the core library's NetWasm.Splitting.LazyModuleHost lacks " +
                (unknown == default ? CodeSplittingLibrary.Unknown : CodeSplittingLibrary.NotLoaded) + ", which a split build needs.");
        }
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
        // What runs before each piece loads: the compile's own analysis of the same program with that piece's bodies
        // stubbed out, so a failure only it meets is the compiler's, not the program's. It is held to the whole
        // program's fact answers: the main module is compiled with those, so code they keep runs before the piece loads.
        // The analyses are independent, so they run side by side; each keeps only the keys it reached. A piece the
        // analysis fails on is reported in piece order; any other exception is a compiler bug and surfaces as it is
        // (LargeStackThreads rethrows it).
        var pieceRoots = roots.ToArray();
        var reached = new (HashSet<EntityKey> Methods, HashSet<string> Constructed)[pieceRoots.Length];
        var failures = new ExceptionDispatchInfo?[pieceRoots.Length];
        var next = -1;
        void Analyze()
        {
            for (var index = Interlocked.Increment(ref next); index < pieceRoots.Length;
                 index = Interlocked.Increment(ref next))
            {
                var (piece, lambdas) = pieceRoots[index];
                try
                {
                    var without = reachability.Reach(metadata, preparation,
                        new CodeSplittingStubs(lambdas.ToHashSet(), unknownInstance) { HeldFacts = program.Facts }).Program;
                    reached[index] = ([.. without.Methods.Keys], [.. without.ConstructedMethods.Keys]);
                }
                catch (CompilerException exception)
                {
                    failures[index] = ExceptionDispatchInfo.Capture(Invariant(
                        $"lazily loaded piece '{piece}' could not be analyzed on its own: " + exception.Diagnostic.Message,
                        exception));
                }
            }
        }
        // One piece, or a host without threads (which reports one processor), analyzes on the calling thread. Each
        // analysis holds its own whole-program reach, so at most MaxSideBySideAnalyses run at once: at 50 pieces, one
        // per processor (16) peaked at seven times the memory of one at a time.
        var workers = Math.Min(pieceRoots.Length, Math.Min(Environment.ProcessorCount, MaxSideBySideAnalyses));
        if (workers <= 1)
            Analyze();
        else
            LargeStackThreads.Run(workers, _ => Analyze());
        foreach (var failure in failures) failure?.Throw();
        var before = new Dictionary<string, (HashSet<EntityKey> Methods, HashSet<string> Constructed)>(StringComparer.Ordinal);
        for (var index = 0; index < pieceRoots.Length; index++) before[pieceRoots[index].Key] = reached[index];

        // The program's own roots stay where the host and the runtime find them.
        var pinned = new HashSet<EntityKey>(library);
        foreach (var export in program.Exports) pinned.Add(export.Method);
        if (program.EntryPoint is { } entry) pinned.Add(entry.Key);
        foreach (var initializer in program.ModuleInitializers) pinned.Add(initializer);
        foreach (var callback in program.NativeCallbacks.Values) pinned.Add(callback.Definition.Key);
        foreach (var callback in program.HostCallbacks) { pinned.Add(callback.ImportMethod); pinned.Add(callback.Invoke.Definition.Key); }
        bool Pinned(MethodInstanceModel method) =>
            pinned.Contains(method.Definition.Key) || program.GeneratedCallees.Contains(method.CanonicalName);

        var pieces = roots.Keys.ToArray();
        string? Owner(EntityKey definition, bool constructed, string name)
        {
            foreach (var (piece, lambdas) in roots)
            {
                if (lambdas.Contains(definition))
                    return roots.Count(other => other.Value.Contains(definition)) == 1 ? piece : null;
            }
            string? owner = null;
            foreach (var piece in pieces)
            {
                var reachedBefore = before[piece];
                var runsBefore = constructed ? reachedBefore.Constructed.Contains(name) : reachedBefore.Methods.Contains(definition);
                if (runsBefore) continue;
                // Needed by two pieces together: it stays in the main module.
                if (owner is not null) return null;
                owner = piece;
            }
            return owner;
        }

        var direct = pieces.ToDictionary(piece => piece, _ => ImmutableHashSet.CreateBuilder<EntityKey>(), StringComparer.Ordinal);
        var instances = pieces.ToDictionary(piece => piece, _ => ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var (key, body) in program.Methods)
        {
            if (!Pinned(body.Method) && Owner(key, false, body.Method.CanonicalName) is { } owner) direct[owner].Add(key);
        }
        foreach (var (name, body) in program.ConstructedMethods)
        {
            if (!Pinned(body.Method) && Owner(body.Method.Definition.Key, true, name) is { } owner) instances[owner].Add(name);
        }
        var plans = ImmutableArray.CreateBuilder<CodeSplittingPiecePlan>();
        foreach (var piece in pieces)
        {
            if (direct[piece].Count + instances[piece].Count == 0)
            {
                if (logger.IsEnabled(LogLevel.Warning)) LogEmptyPiece(logger, piece, null);
            }
            plans.Add(new(piece, [.. roots[piece]], direct[piece].ToImmutable(), instances[piece].ToImmutable()));
        }
        return new CodeSplittingPartition(plans.ToImmutable(), notLoaded);
    }

    private static CompilerException Invariant(string message, Exception? inner = null) =>
        new(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "code splitting: " + message), inner);
}
