// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class CorpusCompilationCellsSelectorTests
{
    [Fact]
    public void NullCompilationFailsBeforeExpansion()
    {
        var matrices = new Matrices([]);
        var selector = Selector(matrices);

        var error = Assert.Throws<ArgumentNullException>(() => selector.Select(null!));

        Assert.Equal("compilation", error.ParamName);
        Assert.Empty(matrices.Requests);
    }

    [Fact]
    public void UnnamedMatrixPreservesDefaultWithoutExpansion()
    {
        var matrices = new Matrices([]);

        var result = Selector(matrices).Select(Compilation(CilProfile.Release, null));

        Assert.True(result.IsDefault);
        Assert.Empty(matrices.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectionPreservesMatchingCellsAndTheirOrder(bool emitted)
    {
        var profile = emitted ? CilProfile.Emitted : CilProfile.Release;
        var first = new CorpusMatrixCell(profile, WasmTarget.Wasm64, CorpusWasmForm.Optimized);
        var second = new CorpusMatrixCell(profile, WasmTarget.Wasm32, CorpusWasmForm.Direct);
        var matrices = new Matrices([new(CilProfile.Debug, WasmTarget.Wasm32, CorpusWasmForm.Direct), first, second]);
        var selection = new CorpusMatrixSelection(CorpusMatrixProfile.Extended);

        var result = Selector(matrices).Select(Compilation(profile, selection));

        Assert.Collection(result, cell => Assert.Same(first, cell), cell => Assert.Same(second, cell));
        var request = Assert.Single(matrices.Requests);
        Assert.Equal(emitted ? CorpusInputKind.Emitted : CorpusInputKind.CSharp, request.Kind);
        Assert.Same(selection, request.Selection);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoMatchingProfileFailsWithoutSubstitution(bool empty)
    {
        var matrices = new Matrices(empty ? [] : [new(CilProfile.Debug, WasmTarget.Wasm32, CorpusWasmForm.Direct)]);
        var compilation = Compilation(CilProfile.Release, new(CorpusMatrixProfile.Fast));

        var error = Assert.Throws<ArgumentException>(() => Selector(matrices).Select(compilation));

        Assert.Equal("compilation", error.ParamName);
        Assert.Contains("outside the selected matrix", error.Message);
        Assert.Single(matrices.Requests);
    }

    [Fact]
    public void ExpansionFailureIsPreservedWithoutRetry()
    {
        var failure = new InvalidOperationException("selection failed");
        var matrices = new Matrices([], failure);

        var error = Assert.Throws<InvalidOperationException>(() =>
            Selector(matrices).Select(Compilation(CilProfile.Release, new(CorpusMatrixProfile.Fast))));

        Assert.Same(failure, error);
        Assert.Single(matrices.Requests);
    }

    [Fact]
    public void WithoutASweepACellRunsAsItIsCalled()
    {
        var cell = new CorpusMatrixCell(CilProfile.Debug, WasmTarget.Wasm64, CorpusWasmForm.Optimized);

        Assert.Same(cell, CorpusBackendOverride.Parse(null).Run(cell));
    }

    // What a cell runs as is what the selector compiles: the cells of one profile are then one test, and a known
    // difference of one target is left out where that target runs.
    [Theory]
    [InlineData("linked", WasmTarget.Wasm32)]
    [InlineData("linked64", WasmTarget.Wasm64)]
    public void ASweepRunsTheCellsOfAProfileAsOne(string backend, WasmTarget target)
    {
        var sweep = CorpusBackendOverride.Parse(backend);
        var cells = new CorpusMatrixExpander().Expand(CorpusInputKind.CSharp, new(CorpusMatrixProfile.Extended));

        var runs = cells.Select(sweep.Run).Distinct().ToArray();

        Assert.Equal(16, cells.Length);
        Assert.Equal([new(CilProfile.Debug, target, CorpusWasmForm.Direct, CorpusExecutionBackend.Linked),
            new(CilProfile.Release, target, CorpusWasmForm.Direct, CorpusExecutionBackend.Linked)], runs);
        Assert.All(runs, run => Assert.Equal(run, Assert.Single(
            new CorpusCompilationCellsSelector(new Matrices([]), sweep).Select(Compilation(run.Profile, null)))));
    }

    // A linked sweep runs each compiled profile once on the linked runtime,
    // whatever the fixture selects.
    [Theory]
    [InlineData(nameof(CilProfile.Debug), false, "linked", WasmTarget.Wasm32)]
    [InlineData(nameof(CilProfile.Release), true, "linked", WasmTarget.Wasm32)]
    [InlineData(nameof(CilProfile.Emitted), true, "linked", WasmTarget.Wasm32)]
    [InlineData(nameof(CilProfile.Debug), false, "linked64", WasmTarget.Wasm64)]
    [InlineData(nameof(CilProfile.Emitted), true, "linked64", WasmTarget.Wasm64)]
    public void ALinkedSweepRunsEachProfileOnTheLinkedRuntime(string name, bool selected, string backend, WasmTarget target)
    {
        var profile = Enum.Parse<CilProfile>(name);
        var matrices = new Matrices([]);
        var selector = new CorpusCompilationCellsSelector(matrices, CorpusBackendOverride.Parse(backend));

        var result = selector.Select(Compilation(profile, selected ? new(CorpusMatrixProfile.Extended) : null));

        Assert.Equal(new CorpusMatrixCell(profile, target, CorpusWasmForm.Direct, CorpusExecutionBackend.Linked),
            Assert.Single(result));
        Assert.Empty(matrices.Requests);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("linked", true)]
    [InlineData("linked64", true)]
    public void TheBackendOverrideIsUnsetOrLinked(string? value, bool linked) =>
        Assert.Equal(linked ? CorpusExecutionBackend.Linked : null, CorpusBackendOverride.Parse(value).Backend);

    [Theory]
    [InlineData("simulated")]
    [InlineData("Linked")]
    [InlineData("linked32")]
    public void AnyOtherBackendOverrideIsRejected(string value) =>
        Assert.Contains("NETWASM_CORPUS_BACKEND", Assert.Throws<InvalidOperationException>(() =>
            CorpusBackendOverride.Parse(value)).Message, StringComparison.Ordinal);

    private static ICorpusCompilationCellsSelector Selector(Matrices matrices) =>
        Assert.IsAssignableFrom<ICorpusCompilationCellsSelector>(
            new CorpusCompilationCellsSelector(matrices, CorpusBackendOverride.Parse(null)));

    private static CorpusCompilation Compilation(CilProfile profile, CorpusMatrixSelection? selection)
    {
        var artifact = new CorpusArtifact("fixture.dll", "", "sha", "", "sdk", []);
        return new(new("Selection", "Selection", "source", [0]) { Matrix = selection }, profile, artifact, artifact, "in-memory");
    }

    private sealed class Matrices(ImmutableArray<CorpusMatrixCell> cells, Exception? failure = null) : ICorpusMatrixExpander
    {
        public List<(CorpusInputKind Kind, CorpusMatrixSelection Selection)> Requests { get; } = [];

        public ImmutableArray<CorpusMatrixCell> Expand(CorpusInputKind inputKind, CorpusMatrixSelection selection)
        {
            Requests.Add((inputKind, selection));
            if (failure is not null) throw failure;
            return cells;
        }
    }
}
