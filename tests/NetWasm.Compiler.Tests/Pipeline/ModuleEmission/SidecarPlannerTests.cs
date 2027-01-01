// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class SidecarPlannerTests
{
    private const string Interop = "System.Runtime.InteropServices";
    private static readonly RuntimeTypeSymbolTable Names = new([new(1, "Order", "App", "App.Order", "App.Order")], [], [5, 6]);
    private static readonly ImmutableHashSet<int> Unnamed = [1];

    [Theory]
    [InlineData("LoadTypeSymbols", Interop, "ProgramSidecars", true, true)]
    [InlineData("LoadTypeSymbols", Interop, "ProgramSidecars", false, false)]
    [InlineData("Load", Interop, "ProgramSidecars", true, false)]
    [InlineData("LoadTypeSymbols", "Mine", "ProgramSidecars", true, false)]
    [InlineData("LoadTypeSymbols", Interop, "Other", true, false)]
    public void TypeNamesAreLoadedWhereCoreLibsLoaderIsReached(string method, string space, string type, bool emitted, bool loads)
    {
        var planned = Plan(method, "s_descriptor", true, space, type, EmissionFixtures.Options with { EmitTypeNames = emitted });

        Assert.Equal(loads, planned.Request.LoadTypeSymbols);
        Assert.Equal(("app.wasm", planned.TypeSymbols.Digest), (planned.Request.ProgramFileName, planned.Request.TypeSymbolsDigest));
        // A file that leaves other names out is another build's.
        Assert.Equal(loads, !planned.TypeSymbols.Digest.SequenceEqual(Names.Digest));
        Assert.Equal(Names.Symbols, planned.TypeSymbols.Symbols);
        // Only the names a program loads are worth looking for those it can never read.
        Assert.Equal(loads ? Unnamed : [], planned.TypeSymbols.UnnamedTypeIds);
    }

    [Fact]
    public void AHotReloadBuildKeepsEveryNameForItsEdits()
    {
        var planned = Plan("LoadTypeSymbols", "s_descriptor", true, Interop, "ProgramSidecars",
            EmissionFixtures.Options with { EmitTypeNames = true, HotReloadAssemblies = ["App"] });

        Assert.True(planned.Request.LoadTypeSymbols);
        Assert.Same(Names, planned.TypeSymbols);
    }

    [Theory]
    [InlineData("s_descriptor", true, Interop, "ProgramSidecars", 64)]
    [InlineData("s_descriptor", false, Interop, "ProgramSidecars", null)]
    [InlineData("s_other", true, Interop, "ProgramSidecars", null)]
    [InlineData("s_descriptor", true, "Mine", "ProgramSidecars", null)]
    [InlineData("s_descriptor", true, Interop, "Other", null)]
    public void TheDescriptorsWordIsCoreLibsReachedStatic(string field, bool isStatic, string space, string type, int? address) =>
        Assert.Equal(address, Plan("Run", field, isStatic, space, type, EmissionFixtures.Options).Request.DescriptorSlotAddress);

    private static PlannedSidecars Plan(string method, string field, bool isStatic, string space, string type, CompilerOptions options)
    {
        var owner = ValidationTestData.Type() with { Namespace = space, Name = type };
        var services = EmissionFixtures.Services(
            EmissionFixtures.Fake<ITypeRepository>((_, _) => owner),
            EmissionFixtures.Fake<IFieldRepository>((_, arguments) =>
                new FieldDefinitionModel((EntityKey)arguments[0]!, owner.Key, field, CliValueKind.I4, isStatic)),
            EmissionFixtures.Fake<IMethodRepository>((_, _) => ValidationTestData.Method() with { Name = method }));
        var layouts = EmissionFixtures.Layouts();
        var planner = new SidecarPlanner(
            EmissionFixtures.Fake<IRuntimeTypeSymbolTableBuilder>((_, arguments) =>
            {
                Assert.Same(layouts, arguments[0]);
                Assert.Same(services.TypeDefinitions, arguments[2]);
                return Names;
            }),
            EmissionFixtures.Fake<ITypeIdentityResolverFactory>((_, _) => null),
            EmissionFixtures.Fake<IAssemblyIdentityFormatterFactory>((_, _) => null),
            EmissionFixtures.Fake<IRuntimeTypeAssemblyResolverFactory>((_, _) => null),
            EmissionFixtures.Fake<IStaticFieldLayoutProviderFactory>((_, _) =>
                EmissionFixtures.Fake<IStaticFieldLayoutProvider>((_, _) => new StaticFieldLayout(64))),
            EmissionFixtures.Fake<IUnnamedTypeFinder>((_, arguments) =>
            {
                Assert.Same(layouts, arguments[2]);
                return Unnamed;
            }));
        var program = ValidationTestData.Program() with
        {
            Fields = new[] { new EntityKey(EmissionFixtures.App, 0x04000001) }.ToProgramSet(),
        };
        return planner.Plan(EmissionFixtures.Snapshot, services, program, layouts, options);
    }
}
