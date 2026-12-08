// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Splitting;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Splitting;

// Cuts the emitted application module by the partition's methods: each piece takes the functions its methods compiled
// to, and the main module keeps a stand-in at each moved function's index (docs/code-splitting.md).
internal static class CodeSplittingModuleCutter
{
    public static (byte[] Main, ImmutableArray<CodeSplittingPiece> Pieces) Cut(
        CodeSplittingPartition partition, WasmModuleEmissionResult emitted, System.Func<Core.EntityKey, string> name)
    {
        var indices = emitted.FunctionIndices ?? throw new System.InvalidOperationException(
            "The emitted module does not say which function each method compiled to.");
        var requests = ImmutableArray.CreateBuilder<WasmSplitPieceRequest>(partition.Pieces.Length);
        foreach (var piece in partition.Pieces)
        {
            var functions = new SortedSet<uint>();
            foreach (var method in piece.Methods)
            {
                if (indices.DirectMethods.TryGetValue(method, out var index)) functions.Add((uint)index.Value);
            }
            foreach (var method in piece.ConstructedMethods)
            {
                if (indices.ConstructedMethods.TryGetValue(method, out var index)) functions.Add((uint)index.Value);
            }
            requests.Add(new(piece.Name, [.. functions]));
        }
        // Every stand-in calls the thrower while its piece is not loaded, so an early call throws instead of trapping on
        // an empty table slot.
        if (partition.NotLoaded is not { } key || !indices.DirectMethods.TryGetValue(key, out var thrower))
        {
            throw new Core.CompilerException(new Core.CompilerDiagnostic(Core.DiagnosticCode.CompilerInvariant,
                "code splitting: LazyModuleHost.ThrowNotLoaded, which every piece's stand-ins call, is not in the " +
                "main module."));
        }
        var split = WasmModuleSplitter.Split(new(emitted.Module, requests.ToImmutable(), (uint)thrower.Value));
        // A method whose function stayed in the main module (WasmSplitResult.Kept) is not the piece's.
        var moved = split.Pieces.SelectMany(piece => piece.Functions).ToHashSet();
        var pieces = split.Pieces
            .Select((piece, number) => new CodeSplittingPiece(piece.Name, number, piece.Module, piece.Functions.Length)
            {
                Methods = [.. partition.Pieces[number].Methods
                    .Where(method => indices.DirectMethods.TryGetValue(method, out var index) && moved.Contains((uint)index.Value))
                    .Select(name)
                    .Concat(partition.Pieces[number].ConstructedMethods.Where(method =>
                        indices.ConstructedMethods.TryGetValue(method, out var index) && moved.Contains((uint)index.Value)))
                    .Order(System.StringComparer.Ordinal)],
            })
            .ToImmutableArray();
        return (split.MainModule, pieces);
    }
}
