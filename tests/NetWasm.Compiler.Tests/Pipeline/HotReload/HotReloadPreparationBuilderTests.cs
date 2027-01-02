// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class HotReloadPreparationBuilderTests
{
    private readonly List<object?[]> _prepared = [];
    private readonly List<object?[]> _validated = [];
    private readonly List<object?[]> _found = [];
    private static readonly EntityKey Receiver = new(new("NetWasm.CoreLib"), 0x06000778);
    private static readonly EntityKey FieldStorage = new(new("NetWasm.CoreLib"), 0x06000776);
    private static readonly EntityKey HostImport = new(new("NetWasm.CoreLib"), 0x06000777);

    [Fact]
    public void AnotherBuildIsPreparedAsItWas()
    {
        Assert.Same(StageFixtures.Prepared, Builder().Prepare(EmissionFixtures.Snapshot, EmissionFixtures.Options));

        Assert.Same(EmissionFixtures.Options, Assert.Single(_prepared)[1]);
        Assert.Empty(_validated);
    }

    // The build's own overrides stay. A verified build's edits add nothing, since its patched module has to equal a full
    // compile's.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void AHotReloadBuildIsValidatedAndLeavesItsTypesOpen(bool overrides, bool verifies, bool hostTakesOutput)
    {
        var options = EmissionFixtures.Options with
        {
            HotReloadAssemblies = ["App"],
            OptimizationOverrides = overrides ? new(LowMemoryUnused: true) : null,
            VerifyCompiledUnits = verifies,
            UseJavaScriptExportBoundary = hostTakesOutput,
            // Without a JavaScript host the option says nothing.
            HostTakesOutput = true,
        };

        var prepared = Builder().Prepare(EmissionFixtures.Snapshot, options);

        Assert.Equal([EmissionFixtures.Snapshot, options], Assert.Single(_validated));
        Assert.Equal(StageFixtures.Prepared, prepared with { ProvesYoungConstructors = StageFixtures.Prepared.ProvesYoungConstructors, TypeNameReceiver = null, Numbers = StageFixtures.Prepared.Numbers, ReachabilityRoots = StageFixtures.Prepared.ReachabilityRoots });
        Assert.False(prepared.ProvesYoungConstructors);
        // What the program itself roots stays, and what an edit may import of the host and what keeps the fields it adds join it.
        Assert.Equal([.. StageFixtures.Prepared.ReachabilityRoots.Methods, HostImport, FieldStorage], prepared.ReachabilityRoots.Methods);
        Assert.Equal([EmissionFixtures.Snapshot, StageFixtures.Prepared.ComponentContract, hostTakesOutput], Assert.Single(_found));
        // Edits add types and static fields where the program has its own, whose tables cannot move.
        Assert.Equal((PatchReserve.HotReload.TypeIds, PatchReserve.HotReload.StaticRoots, 128 * 1024),
            (prepared.Numbers.SpareTypeIds, prepared.Numbers.SpareStaticRoots, prepared.Numbers.Rooms[StaticDataKind.TypeTable]));
        var given = Assert.IsType<CompilerOptions>(Assert.Single(_prepared)[1]).OptimizationOverrides!;
        Assert.Equal(["App"], given.PatchableAssemblies!.Names);
        Assert.Equal(new WasmOptimizationOverrides(LowMemoryUnused: overrides ? true : null,
                UnwrittenStaticFieldFolding: ManagedUnwrittenStaticFieldFolding.Disabled, ProgramTypes: ProgramTypesPolicy.Open,
                PatchAppends: verifies ? PatchAppendPolicy.Nothing : PatchAppendPolicy.Missing),
            given with { PatchableAssemblies = null });
    }

    // An edit's types get their names through a method nothing in the program calls. Without type names they need none.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABuildWithTypeNamesTakesThoseAnEditAdds(bool names)
    {
        var prepared = Builder().Prepare(EmissionFixtures.Snapshot, EmissionFixtures.Options with { HotReloadAssemblies = ["App"], EmitTypeNames = names });

        Assert.Equal(names ? Receiver : null, prepared.TypeNameReceiver);
        Assert.Equal([.. StageFixtures.Prepared.ReachabilityRoots.InvokedMethods, .. names ? new[] { Receiver } : []], prepared.ReachabilityRoots.InvokedMethods);
    }

    // What cannot be built is refused before it is prepared.
    [Fact]
    public void ARefusedBuildIsNotPrepared()
    {
        var builder = new HotReloadPreparationBuilder(
            StageFixtures.Recording<ICompilationPreparationBuilder>(_prepared, StageFixtures.Prepared),
            EmissionFixtures.Fake<IHotReloadRequestValidator>((_, _) => throw new InvalidOperationException("refused")), StageFixtures.Silent<IEditHostImportFinder>(), StageFixtures.Silent<ITypeNameReceiverFinder>(), StageFixtures.Silent<IAddedFieldStorageFinder>());

        Assert.Throws<InvalidOperationException>(() =>
            builder.Prepare(EmissionFixtures.Snapshot, EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }));
        Assert.Empty(_prepared);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new HotReloadPreparationBuilder(null!, StageFixtures.Silent<IHotReloadRequestValidator>(), StageFixtures.Silent<IEditHostImportFinder>(), StageFixtures.Silent<ITypeNameReceiverFinder>(), StageFixtures.Silent<IAddedFieldStorageFinder>()));
        Assert.Throws<ArgumentNullException>("requests", () => new HotReloadPreparationBuilder(StageFixtures.Silent<ICompilationPreparationBuilder>(), null!, StageFixtures.Silent<IEditHostImportFinder>(), StageFixtures.Silent<ITypeNameReceiverFinder>(), StageFixtures.Silent<IAddedFieldStorageFinder>()));
        Assert.Throws<ArgumentNullException>("hostImports", () => new HotReloadPreparationBuilder(StageFixtures.Silent<ICompilationPreparationBuilder>(), StageFixtures.Silent<IHotReloadRequestValidator>(), null!, StageFixtures.Silent<ITypeNameReceiverFinder>(), StageFixtures.Silent<IAddedFieldStorageFinder>()));
        Assert.Throws<ArgumentNullException>("typeNames", () => new HotReloadPreparationBuilder(StageFixtures.Silent<ICompilationPreparationBuilder>(), StageFixtures.Silent<IHotReloadRequestValidator>(), StageFixtures.Silent<IEditHostImportFinder>(), null!, StageFixtures.Silent<IAddedFieldStorageFinder>()));
        Assert.Throws<ArgumentNullException>("addedFields", () => new HotReloadPreparationBuilder(StageFixtures.Silent<ICompilationPreparationBuilder>(), StageFixtures.Silent<IHotReloadRequestValidator>(), StageFixtures.Silent<IEditHostImportFinder>(), StageFixtures.Silent<ITypeNameReceiverFinder>(), null!));
        Assert.Throws<ArgumentNullException>("options", () => Builder().Prepare(EmissionFixtures.Snapshot, null!));
    }

    private HotReloadPreparationBuilder Builder() => new(
        StageFixtures.Recording<ICompilationPreparationBuilder>(_prepared, StageFixtures.Prepared),
        StageFixtures.Recording<IHotReloadRequestValidator>(_validated),
        StageFixtures.Recording<IEditHostImportFinder>(_found, ImmutableArray.Create(HostImport)),
        EmissionFixtures.Fake<ITypeNameReceiverFinder>((_, arguments) =>
        {
            Assert.Same(EmissionFixtures.Snapshot, arguments[0]);
            return Receiver;
        }),
        EmissionFixtures.Fake<IAddedFieldStorageFinder>((_, arguments) =>
        {
            Assert.Same(EmissionFixtures.Snapshot, arguments[0]);
            return ImmutableArray.Create(FieldStorage);
        }));
}
