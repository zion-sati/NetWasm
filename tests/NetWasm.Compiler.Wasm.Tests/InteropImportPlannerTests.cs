// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Wasm.Tests.InteropImportFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

// The planner over fakes of the needs reader and the placer: what it asks them and what the plan it returns says of the
// JavaScript export boundary.
public sealed class InteropImportPlannerTests
{
    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        var fakes = new Fakes();
        Assert.Throws<ArgumentNullException>(() => new InteropImportPlanner(null!, fakes));
        Assert.Throws<ArgumentNullException>(() => new InteropImportPlanner(fakes, null!));
        Assert.Throws<ArgumentNullException>(() => new InteropImportPlanner(fakes, fakes).Build(null!, firstIndex: 0));
    }

    [Fact]
    public void TheReaderIsAskedAboutTheRequestAndThePlacerToPlaceWhatItReadsFromTheFirstIndex()
    {
        var fakes = new Fakes();
        var request = Request();

        var plan = new InteropImportPlanner(fakes, fakes).Build(request, firstIndex: 33);

        Assert.Same(request, fakes.Requested);
        Assert.Same(fakes.Needs, fakes.Placed);
        Assert.Equal(33, fakes.PlacedAt);
        Assert.Equal(99, plan.StringLength.Value);
    }

    [Theory]
    [InlineData(false, WasmModuleProfile.CoreApplication, true)]
    [InlineData(true, WasmModuleProfile.CoreApplication, true)]
    [InlineData(true, WasmModuleProfile.ComponentCoreModule, true)]
    [InlineData(false, WasmModuleProfile.ComponentCoreModule, false)]
    public void ACoreApplicationOrARequestForTheBoundaryUsesTheJavaScriptExportBoundary(
        bool requested, WasmModuleProfile profile, bool expected)
    {
        var fakes = new Fakes();
        var request = Request() with { UseJavaScriptExportBoundary = requested, ModuleProfile = profile };

        var plan = new InteropImportPlanner(fakes, fakes).Build(request, firstIndex: 0);

        Assert.Equal(expected, plan.UseJavaScriptExportBoundary);
        Assert.Equal(expected, fakes.ReadWithBoundary);
    }

    private sealed class Fakes : IInteropImportNeedsReader, IInteropImportPlacer
    {
        public InteropImportNeeds Needs { get; } = new(true, false, true);

        public WasmEmissionRequest? Requested { get; private set; }

        public bool ReadWithBoundary { get; private set; }

        public InteropImportNeeds? Placed { get; private set; }

        public int PlacedAt { get; private set; }

        public InteropImportNeeds Read(WasmEmissionRequest request, bool useJavaScriptExportBoundary)
        {
            Requested = request;
            ReadWithBoundary = useJavaScriptExportBoundary;
            return Needs;
        }

        public InteropImportPlan Place(InteropImportNeeds needs, int firstIndex)
        {
            Placed = needs;
            PlacedAt = firstIndex;
            return new([], OptionalFunctionIndex.At(99), OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing, OptionalFunctionIndex.Missing);
        }
    }
}
