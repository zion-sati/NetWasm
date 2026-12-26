// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ModuleImportObstacleFinderTests
{
    private static readonly MethodInstanceModel Naming = EditedMethodFixtures.Method(0x06000009);

    [Fact]
    public void AnEditedMethodThatMayNameAModuleIsAnObstacle() => Assert.Equal(
        $"{Edited.CanonicalName} may name a module to JSHost.ImportAsync, which only a full compile finds", Find([Naming.CanonicalName], Other, Naming));

    [Fact]
    public void OtherCallsAndProgramsHaveNone()
    {
        Assert.Null(Find([Naming.CanonicalName], Other));
        Assert.Null(Find([], Naming));
    }

    private static string? Find(ImmutableArray<string> naming, params MethodInstanceModel[] called)
    {
        var method = Analyzed(Edited);
        var sites = called.Select((target, index) => new ManagedCallSite(new(new(Edited.CanonicalName), index), ManagedCallOperation.Direct,
            new ManagedMethodIdentity(target.CanonicalName), target, null));
        return new ModuleImportObstacleFinder().Find(EditedMethodFixtures.Edited(Analyzed(Other), method with { Instructions = method.Instructions with { CallSites = [.. sites] } }), naming);
    }
}
