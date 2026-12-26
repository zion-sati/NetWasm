// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class CompilationEmissionBuilderTests
{
    private static readonly EntityKey Receiver = new(new("NetWasm.CoreLib"), 0x06000123);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheModuleIsLoweredPlannedEmittedValidatedAndKept(bool takesNames)
    {
        List<string> calls = [];
        var program = ValidationTestData.Program();
        var services = EmissionFixtures.Services();
        var lowering = ValidationTestData.Lower(program);
        var request = WasmEmissionRequest.Create(program.EntryPoint, lowering.Methods, program.RootMaps, [],
            new Dictionary<string, EntityKey>());
        var planned = new PlannedSidecars(new("app", true, [1], 8), new([new(5, "Shape", null, "Shape", "Shape")], [], [1]));
        ProgramTypeNames? names = null;
        var emission = new WasmModuleEmissionResult([41, 42], 96, [], []);
        var placed = new PlacedModule(new([43], 96, [], []));
        var numbers = new ProgramNumbers();
        using var units = new CompiledUnitState(null);
        T Step<T>(string name, object? result) where T : class => EmissionFixtures.Fake<T>((_, _) =>
        {
            calls.Add(name);
            return result;
        });
        var emitter = EmissionFixtures.Fake<IManagedModuleEmitter>((_, arguments) =>
        {
            calls.Add("emit");
            Assert.Same(planned.Request, ((WasmEmissionRequest)arguments[0]!).Sidecars);
            return emission;
        });
        var builder = new CompilationEmissionBuilder(
            Step<IProgramMetadataServicesFactory>("services", services),
            Step<IProgramLowerer>("lower", lowering),
            Step<IProgramEmitterFactory>("emitter", emitter),
            Step<IEmissionRequestBuilder>("request", request),
            Step<ISidecarPlanner>("sidecars", planned),
            new Invariants(calls),
            Step<IModulePlacerFactory>("placer", EmissionFixtures.Fake<IModulePlacer>((_, arguments) =>
            {
                calls.Add("place");
                names = (ProgramTypeNames?)arguments[3];
                return placed;
            })),
            Step<IProgramNumbersReader>("numbers", numbers),
            Step<IEmittedUnitCommitter>("commit", null),
            new NamedSteps(calls));

        var built = builder.Emit(EmissionFixtures.Snapshot, EmissionFixtures.Preparation(program) with { TypeNameReceiver = takesNames ? Receiver : null }, new(program),
            new(EmissionFixtures.Layouts()), EmissionFixtures.Options, units);

        Assert.Equal(["services", "lower", "emitter", "request", "sidecars", "emission module", "emit", "emission invariants",
            "invariants 2 Wasm32", "emission placement", "placer", "place", "numbers", "commit"], calls);
        Assert.Same(placed, built.Placement);
        Assert.Same(placed.Emission, built.Result);
        Assert.Same(numbers, built.Numbers);
        Assert.Same(lowering, built.Lowering);
        Assert.Same(planned.TypeSymbols, built.TypeSymbols);
        Assert.True(built.ReadsTypeNames);
        // A program that takes edits gets the names of the types they add.
        Assert.Equal(takesNames ? Receiver : (EntityKey?)null, names?.Receiver);
        Assert.Equal(takesNames ? [.. planned.TypeSymbols.Symbols] : [], names?.Types ?? []);
    }

    // A span cannot be boxed for a dispatch proxy.
    private sealed class Invariants(List<string> calls) : IWasmEmissionInvariantValidator
    {
        public void Validate(ReadOnlySpan<byte> bytes, WasmTarget target) => calls.Add($"invariants {bytes.Length} {target}");
    }
}
