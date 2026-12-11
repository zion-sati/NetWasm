// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.ComponentModel.Splitting;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Splitting;

internal interface ICodeSplittingModuleCutter
{
    // The main module and the pieces cut from the emitted application module by the partition's methods, each piece
    // with the names of the methods it took.
    (byte[] Main, ImmutableArray<CodeSplittingPiece> Pieces) Cut(CodeSplittingPartition partition,
        WasmModuleEmissionResult emitted, MetadataCompilationSnapshot metadata, ISymbolFormatter symbols);
}

// Cuts the emitted application module by the partition's methods: each piece takes the functions its methods compiled
// to, and the main module keeps a stand-in at each moved function's index (docs/code-splitting.md).
internal sealed class CodeSplittingModuleCutter(IWasmModuleSplitter splitter, ILogger<CodeSplittingModuleCutter> logger)
    : ICodeSplittingModuleCutter
{
    private static readonly System.Action<ILogger, uint, string, string, string, System.Exception?> LogKept =
        LoggerMessage.Define<uint, string, string, string>(
            LogLevel.Debug,
            new EventId(4330, "CodeSplittingKeptFunction"),
            "Code splitting keeps function {Function} ({Method}) of piece '{Piece}' in the main module: {Reason}.");

    public (byte[] Main, ImmutableArray<CodeSplittingPiece> Pieces) Cut(CodeSplittingPartition partition,
        WasmModuleEmissionResult emitted, MetadataCompilationSnapshot metadata, ISymbolFormatter symbols)
    {
        System.ArgumentNullException.ThrowIfNull(partition);
        System.ArgumentNullException.ThrowIfNull(emitted);
        System.ArgumentNullException.ThrowIfNull(metadata);
        System.ArgumentNullException.ThrowIfNull(symbols);
        var methodModels = metadata.Methods.ToDictionary(method => method.Key);
        // A loop twin (LoopTwins) has no metadata row: it is named as the method it copies.
        string PieceMethodName(EntityKey key) =>
            methodModels.TryGetValue(LoopTwins.IsTwin(key) ? LoopTwins.Original(key) : key, out var method)
                ? symbols.Format(method)
                : key.ToString();
        var indices = emitted.FunctionIndices ?? throw new System.InvalidOperationException(
            "The emitted module does not say which function each method compiled to.");
        var requests = ImmutableArray.CreateBuilder<WasmSplitPieceRequest>(partition.Pieces.Length);
        // What each requested function compiled from, for the log of the functions that stay.
        var methodNames = new Dictionary<uint, string>();
        foreach (var piece in partition.Pieces)
        {
            var functions = new SortedSet<uint>();
            foreach (var method in piece.Methods)
            {
                if (!indices.DirectMethods.TryGetValue(method, out var index)) continue;
                functions.Add((uint)index.Value);
                methodNames[(uint)index.Value] = PieceMethodName(method);
            }
            foreach (var method in piece.ConstructedMethods)
            {
                if (!indices.ConstructedMethods.TryGetValue(method, out var index)) continue;
                functions.Add((uint)index.Value);
                methodNames[(uint)index.Value] = method;
            }
            requests.Add(new(piece.Name, [.. functions]));
        }
        // Every stand-in calls LazyModuleHost.NotLoaded while its piece is not loaded, so the host names the piece before
        // the stand-in stops the program, rather than a bare trap on an empty table slot.
        if (partition.NotLoaded is not { } key || !indices.DirectMethods.TryGetValue(key, out var thrower))
        {
            throw new Core.CompilerException(new Core.CompilerDiagnostic(Core.DiagnosticCode.CompilerInvariant,
                "code splitting: LazyModuleHost.NotLoaded, which every piece's stand-ins call, is not in the " +
                "main module."));
        }
        var split = splitter.Split(new(emitted.Module, requests.ToImmutable(), (uint)thrower.Value));
        // A method whose function stayed in the main module (WasmSplitResult.Kept) is not the piece's.
        var moved = split.Pieces.SelectMany(piece => piece.Functions).ToHashSet();
        var kept = split.Kept.ToDictionary(entry => entry.Function, entry => entry.Reason);
        var keptCounts = new int[requests.Count];
        for (var number = 0; number < requests.Count; number++)
        {
            foreach (var function in requests[number].Functions)
            {
                if (!kept.TryGetValue(function, out var reason)) continue;
                keptCounts[number]++;
                if (logger.IsEnabled(LogLevel.Debug))
                    LogKept(logger, function, methodNames[function], requests[number].Name, reason, null);
            }
        }
        var pieces = split.Pieces
            .Select((piece, number) => new CodeSplittingPiece(piece.Name, number, piece.Module, piece.Functions.Length)
            {
                KeptFunctionCount = keptCounts[number],
                Methods = [.. partition.Pieces[number].Methods
                    .Where(method => indices.DirectMethods.TryGetValue(method, out var index) && moved.Contains((uint)index.Value))
                    .Select(PieceMethodName)
                    .Concat(partition.Pieces[number].ConstructedMethods.Where(method =>
                        indices.ConstructedMethods.TryGetValue(method, out var index) && moved.Contains((uint)index.Value)))
                    .Order(System.StringComparer.Ordinal)],
            })
            .ToImmutableArray();
        return (split.MainModule, pieces);
    }
}
