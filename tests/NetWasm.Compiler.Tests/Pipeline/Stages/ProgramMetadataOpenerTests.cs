// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class ProgramMetadataOpenerTests
{
    // Every library a barebones import names is one it does not link, which its checker reports.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABarebonesProgramLinksNoLibrary(bool barebones)
    {
        var bound = new List<object?[]>();
        var options = EmissionFixtures.Options with { Barebones = barebones, LinkedNativeLibraries = [] };

        new ProgramMetadataOpener(StageFixtures.Silent<IMetadataCompilationLoader>(),
            StageFixtures.Recording<INativeImportBinderFactory>(bound),
            StageFixtures.Silent<INativeVariadicCallPlannerFactory>(),
            StageFixtures.Silent<ICallReplacementApplier>()).Open(options, null);

        Assert.Equal(barebones ? null : (object?)options.LinkedNativeLibraries, Assert.Single(Assert.Single(bound)));
    }

    [Theory]
    [InlineData(null, "obj/App.dll")]
    [InlineData("edit/App.dll", "edit/App.dll")]
    public void ReadsTheEntryAssemblyWhereItIsNow(string? image, string expected)
    {
        var loaded = new List<object?[]>();
        var options = EmissionFixtures.Options with { EntryAssemblyPath = "obj/App.dll", EntryAssemblyImagePath = image };

        new ProgramMetadataOpener(StageFixtures.Recording<IMetadataCompilationLoader>(loaded),
            StageFixtures.Silent<INativeImportBinderFactory>(),
            StageFixtures.Silent<INativeVariadicCallPlannerFactory>(),
            StageFixtures.Silent<ICallReplacementApplier>()).Open(options, null);

        Assert.Equal(expected, Assert.Single(loaded)[0]);
    }
}
