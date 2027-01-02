// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class PatchedCompilationKeeperTests
{
    private static readonly Guid Compile = Guid.NewGuid();
    private static readonly Guid LastUnits = Guid.NewGuid();
    private static readonly Guid Analyzed = Guid.NewGuid();

    private readonly List<object?[]> _kept = [];
    private readonly List<object?[]> _recorded = [];
    private readonly WrittenModules _written = new();

    private static readonly ProgramWarning Warning = new(NetWasm.Compiler.Core.DiagnosticCode.MissingApi, "Unit.M()", "a member is missing");

    private static EarlyCutoffEmission Served(byte[]? methodSymbols = null) => new([9], 1, "patched\n")
    {
        Kept = new([8], [], [], []) { Compile = Guid.NewGuid(), Units = LastUnits, Analyzed = Analyzed },
        Facts = new("options", 96, StageFixtures.Manifest, [], ["feature"], 7, true, [5], methodSymbols) { SlottedFunctions = [4, 7], Warnings = [Warning] },
    };

    [Theory]
    [InlineData("module")]
    [InlineData("kept")]
    [InlineData("facts")]
    [InlineData("type symbols")]
    public void ACutoffThatServedNoWholeCompileKeepsNothing(string missing)
    {
        var served = Served();

        Assert.Null(Keep(missing switch
        {
            "module" => served with { Module = null },
            "kept" => served with { Kept = null },
            "facts" => served with { Facts = null },
            _ => served with { Facts = served.Facts! with { TypeSymbols = null } },
        }));

        Assert.Empty(_kept);
        Assert.Empty(_recorded);
        Assert.Empty(_written.Modules);
    }

    // A sidecar is never empty, so kept facts that read an absent one as empty have none.
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    public void APatchedModuleIsKeptWithItsFacts(int? methodSymbols)
    {
        var module = Keep(Served(methodSymbols is { } length ? new byte[length] : null))!;

        Assert.Equal([9], module.ApplicationModule);
        Assert.True(module.PatchedLastCompile);
        Assert.Equal((96, 7, true), (module.StaticDataEnd, module.EntryPointToken, module.SynchronousEntry));
        Assert.Equal(["feature"], module.RuntimeFeatures);
        Assert.Equal([4, 7], module.SlottedFunctions);
        Assert.Equal([Warning], module.Warnings);
        Assert.Equal([5], module.TypeSymbols!.Bytes);
        Assert.Equal(methodSymbols == 1, module.MethodSymbols is not null);
        var kept = Assert.Single(_kept);
        Assert.Equal("units", kept[0]);
        var compile = Assert.IsType<Func<UnitKeptCompile>>(kept[1])();
        Assert.Equal([9], compile.Module);
        Assert.Equal([5], compile.TypeSymbols);
        Assert.NotEmpty(compile.Facts);
        Assert.Equal((Compile, LastUnits, Analyzed), (compile.Compile, compile.Units, compile.Analyzed));
        Assert.Equal(StageFixtures.Inputs.Report + "patched\n",
            Assert.IsType<CompilationInputObservation>(Assert.Single(_recorded)[0]).Report);
        Assert.False(Assert.IsType<CompilationInputObservation>(Assert.Single(_recorded)[0]).StartsAgain);
        Assert.Equal([9], Assert.Single(_written.Modules));
    }

    // The files with the same bytes as the last compile's need not be written again.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TellsWhichNamesAreTheLastCompiles(bool types, bool methods)
    {
        var served = Served([6]);
        var last = served.Kept! with { TypeSymbols = types ? [5] : [4], MethodSymbols = methods ? [6] : null };

        var module = Keep(served with { Kept = last })!;

        Assert.Equal(new UnitCarriedFiles(last.Compile, types, methods), Assert.IsType<Func<UnitKeptCompile>>(Assert.Single(_kept)[1])().Carried);
        Assert.Equal((types, methods), (module.TypeSymbols!.IsUnchanged, module.MethodSymbols!.IsUnchanged));
    }

    [Fact]
    public void ACompileWithoutMethodNamesCarriesNone()
    {
        var served = Served();

        Keep(served with { Kept = served.Kept! with { MethodSymbols = [6] } });

        Assert.False(Assert.IsType<Func<UnitKeptCompile>>(Assert.Single(_kept)[1])().Carried!.MethodSymbols);
    }

    [Fact]
    public void TheResultSaysWhatTheEditIsToARunningProgram()
    {
        var (content, changes, ledger) = (new PatchContent([3], []), new BaseModuleChanges("base", [3], [], null), new PatchLedger(8, 16, 1, 4, 5));
        var places = new Dictionary<string, ImmutableArray<SuspensionPoint>> { ["App::Added"] = [new(1, "yield", "")] }.ToFrozenDictionary();
        var served = Served();

        var module = Keep(served with { Content = content, Suspensions = places, RestartReason = "again", Facts = served.Facts! with { BaseChanges = changes, PatchLedger = ledger, HotReloadId = "served" } })!;

        Assert.Same(content, module.PatchContent);
        Assert.Same(changes, module.BaseChanges);
        Assert.Same(ledger, module.PatchLedger);
        Assert.Equal("served", module.HotReloadId);
        Assert.Equal("again", module.RestartReason);
        Assert.Same(places, _recorded[0][1]);
        Assert.True(Assert.IsType<CompilationInputObservation>(Assert.Single(_recorded)[0]).StartsAgain);
    }

    private ModuleCompilationResult? Keep(EarlyCutoffEmission served) => new PatchedCompilationKeeper(
        EmissionFixtures.Fake<IKeptCompileWriter>((_, arguments) =>
        {
            // The compile is kept once its inputs are.
            Assert.Single(_recorded);
            _kept.Add(arguments);
            return null;
        }),
        StageFixtures.Recording<ICompilationInputRecorder>(_recorded), _written).Keep(EmissionFixtures.Options, EmissionFixtures.Snapshot,
        StageFixtures.Inputs with { Compile = Compile }, served);
}
