// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesEmissionPolicySelectorTests
{
    [Fact]
    public void NothingThatNeedsARuntimeIsChosen()
    {
        var program = ValidationTestData.Program();
        var request = NetWasm.Compiler.Wasm.Emission.WasmEmissionRequest.Create(program.EntryPoint!, ValidationTestData.Lower(program).Methods,
            program.RootMaps, [], System.Collections.Immutable.ImmutableDictionary<string, NetWasm.Compiler.Core.EntityKey>.Empty);
        var chosen = request with
        {
            VerifyProofs = true,
            CheckAccesses = true,
            FoldImplicitThrows = true,
            ReferenceWriteBarrier = true,
            InlineObjectAllocation = true,
            TestEntries = true,
        };
        var settings = EmissionFixtures.Settings();
        var asked = new List<object?[]>();

        var selected = new BarebonesEmissionPolicySelector(StageFixtures.Recording<IEmissionPolicySelector>(asked, chosen)).Select(request, settings);

        Assert.Equal([request, settings], Assert.Single(asked));
        Assert.Equal(chosen with
        {
            VerifyProofs = false,
            CheckAccesses = false,
            FoldImplicitThrows = false,
            ReferenceWriteBarrier = false,
            InlineObjectAllocation = false,
            DefinesThrowFunction = false,
            ReservesCallbackReadiness = false,
            TestEntries = false,
        }, selected);
    }

    [Fact]
    public void NeedsTheOrdinaryChoices() =>
        Assert.Throws<ArgumentNullException>("policies", () => new BarebonesEmissionPolicySelector(null!));
}
