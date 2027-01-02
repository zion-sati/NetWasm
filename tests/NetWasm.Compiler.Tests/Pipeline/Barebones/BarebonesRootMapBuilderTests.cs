// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesRootMapBuilderTests
{
    // Nothing collects a barebones program's references, so no method keeps any for a collector.
    [Fact]
    public void ABarebonesMethodHoldsNoRoots()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var program = ValidationTestData.Program() with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("constructed", method).ToProgramDictionary(),
        };

        var mapped = Analyze(program);

        Assert.Equal(program.Methods.Keys, mapped.RootMaps.Keys);
        Assert.Equal(["constructed"], mapped.ConstructedRootMaps.Keys);
        Assert.All(mapped.RootMaps.Values.Concat(mapped.ConstructedRootMaps.Values), map =>
        {
            Assert.Equal(method.Method.Definition.Key, map.Method);
            Assert.Equal(0, map.SlotCount);
            Assert.Empty(map.Safepoints);
        });
    }

    [Fact]
    public void AMissingProgramIsRefused() => Assert.Throws<ArgumentNullException>("program", () => Analyze(null!));

    private static ReachableProgram Analyze(ReachableProgram program) =>
        new BarebonesRootMapBuilder().Analyze(EmissionFixtures.Snapshot, StageFixtures.Layouts, program, IdleTargetPolicy.OneCollectingTarget);
}
