// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedMethodStructurerTests
{
    private static readonly WasmMethodLoweringResult Lowering =
        new(ImmutableDictionary<EntityKey, StructuredMethod>.Empty, ImmutableDictionary<string, StructuredMethod>.Empty);

    // A definition's body is known by its key, an instantiation's by its name, and what was structured is checked.
    [Fact]
    public void StructuresDefinitionsAndInstantiationsAsTheBuildIsSet()
    {
        var plain = EditedMethodFixtures.Analysis(Method(0x06000001));
        var generic = EditedMethodFixtures.Analysis(Instantiation(0x06000002));
        var preparation = Preparation();
        object?[] built = [], validated = [];
        var structurer = new EditedMethodStructurer(
            EmissionFixtures.Fake<IWasmMethodProgramBuilder>((_, arguments) => { built = arguments; return Lowering; }),
            EmissionFixtures.Fake<IStructuredProgramInvariantValidator>((_, arguments) => { validated = arguments; return null; }));

        Assert.Same(Lowering, structurer.Structure(Edited(plain, generic), preparation, ValidationTestData.Symbols()));

        Assert.Equal([KeyValuePair.Create(plain.Method.Definition.Key, plain.Body)], Assert.IsAssignableFrom<IEnumerable<KeyValuePair<EntityKey, ManagedMethodBody>>>(built[0]));
        Assert.Equal([KeyValuePair.Create(generic.Method.CanonicalName, generic.Body)], Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, ManagedMethodBody>>>(built[1]));
        Assert.Equal(preparation.OptimizationSettings.BranchPrefixDuplication, built[2]);
        Assert.Equal(preparation.OptimizationSettings.DispatcherElimination, built[3]);
        Assert.Same(Lowering, validated[1]);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var structurer = new EditedMethodStructurer(EmissionFixtures.Fake<IWasmMethodProgramBuilder>((_, _) => Lowering),
            EmissionFixtures.Fake<IStructuredProgramInvariantValidator>((_, _) => null));

        Assert.Throws<ArgumentNullException>("analyzed", () => structurer.Structure(null!, Preparation(), ValidationTestData.Symbols()));
        Assert.Throws<ArgumentNullException>("preparation", () => structurer.Structure(Edited(), null!, ValidationTestData.Symbols()));
    }
}
