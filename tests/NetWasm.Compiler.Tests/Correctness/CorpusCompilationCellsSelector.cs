// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

internal interface ICorpusCompilationCellsSelector
{
    ImmutableArray<CorpusMatrixCell> Select(CorpusCompilation compilation);
}

// NETWASM_CORPUS_BACKEND=linked runs every executed fixture on the linked
// runtime in place of the cells it selects; with NETWASM_CORPUS_GC_STRESS=1 that
// sweeps the corpus for references a collection frees while they are in use.
// It runs wasm32 alone, whatever a test's cell is called; linked64 runs wasm64.
internal sealed record CorpusBackendOverride(CorpusExecutionBackend? Backend, WasmTarget Target = WasmTarget.Wasm32)
{
    public static CorpusBackendOverride Parse(string? value) => value switch
    {
        null or "" => new(Backend: null),
        "linked" => new(CorpusExecutionBackend.Linked),
        "linked64" => new(CorpusExecutionBackend.Linked, WasmTarget.Wasm64),
        _ => throw new InvalidOperationException("NETWASM_CORPUS_BACKEND must be linked or linked64 when it is set"),
    };

    // The cell as it runs: a linked sweep keeps only its profile, whatever the cell is called.
    public CorpusMatrixCell Run(CorpusMatrixCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        return Backend is { } linked ? new(cell.Profile, Target, CorpusWasmForm.Direct, linked) : cell;
    }
}

internal sealed class CorpusCompilationCellsSelector(
    ICorpusMatrixExpander matrices,
    CorpusBackendOverride backend) : ICorpusCompilationCellsSelector
{
    public ImmutableArray<CorpusMatrixCell> Select(CorpusCompilation compilation)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        if (backend.Backend == CorpusExecutionBackend.Linked)
        {
            return [new(compilation.Profile, backend.Target, CorpusWasmForm.Direct, CorpusExecutionBackend.Linked)];
        }
        if (compilation.Fixture.Matrix is not { } selection)
        {
            return default;
        }
        var inputKind = compilation.Profile == CilProfile.Emitted ? CorpusInputKind.Emitted : CorpusInputKind.CSharp;
        var cells = matrices.Expand(inputKind, selection)
            .Where(cell => cell.Profile == compilation.Profile).ToImmutableArray();
        if (cells.IsEmpty)
        {
            throw new ArgumentException("Compilation profile is outside the selected matrix.", nameof(compilation));
        }
        return cells;
    }
}
