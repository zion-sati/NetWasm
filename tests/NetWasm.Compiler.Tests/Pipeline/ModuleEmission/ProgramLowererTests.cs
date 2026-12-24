// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class ProgramLowererTests
{
    private readonly List<string> _steps = [];
    private readonly WasmMethodLoweringResult _lowering = new([], []);
    private readonly IMethodOutlineProvider _outlines = EmissionFixtures.Fake<IMethodOutlineProvider>((_, _) => null);
    private object?[]? _built;
    private object?[]? _validated;

    [Fact]
    public void WithoutUnitsEveryMethodIsStructured()
    {
        Assert.Same(_lowering, Lower(null, EmissionFixtures.Options));

        Assert.Equal(["emission lowering", "emission structured invariants"], _steps);
        Assert.Null(_built![4]);
        Assert.Same(_lowering, _validated![1]);
    }

    [Fact]
    public void ReusedUnitsGiveOutlines()
    {
        using var units = new CompiledUnitState(null);

        Lower(units, EmissionFixtures.Options);

        Assert.Equal(["emission outlines", "emission lowering", "emission structured invariants"], _steps);
        Assert.Same(_outlines, _built![4]);
    }

    [Fact]
    public void DiagnosticsNeedEveryMethodsStructure()
    {
        using var units = new CompiledUnitState(null);

        Lower(units, EmissionFixtures.Options with { DiagnosticTracePath = "trace" });

        Assert.Null(_built![4]);
    }

    private WasmMethodLoweringResult Lower(CompiledUnitState? units, CompilerOptions options)
    {
        var program = ValidationTestData.Program();
        var lowerer = new ProgramLowerer(
            EmissionFixtures.Fake<IMethodOutlineProviderFactory>((_, arguments) =>
            {
                Assert.Same(units, arguments[0]);
                Assert.Same(program.Methods, arguments[1]);
                return _outlines;
            }),
            EmissionFixtures.Fake<IWasmMethodProgramBuilder>((_, arguments) =>
            {
                _built = arguments;
                return _lowering;
            }),
            EmissionFixtures.Fake<IStructuredProgramInvariantValidator>((_, arguments) =>
            {
                _validated = arguments;
                return null;
            }),
            new NamedSteps(_steps));
        return lowerer.Lower(program, EmissionFixtures.Preparation(program), options, units, ValidationTestData.Symbols());
    }
}
