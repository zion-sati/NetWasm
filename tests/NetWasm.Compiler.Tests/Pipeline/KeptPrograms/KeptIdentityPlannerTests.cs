// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptIdentityPlannerTests
{
    private static readonly CliTypeIdentity Unit = Edited.DeclaringType;

    [Fact]
    public void AnAnalyzedProgramNamesWhatItsBodiesDo() =>
        Assert.Contains(Unit.CanonicalName, new KeptIdentityPlanner().Plan(Kept(Body(Edited, StaticTypeObject))).Types.Keys);

    // A body nothing read names what it did.
    [Fact]
    public void AKeptProgramAddsWhatItsEditedBodiesName()
    {
        var other = CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Before", false);
        var unread = ManagedMethodBody.From(Other, new KeptMethodBodySource(Other, new([], [], []), null, EmissionFixtures.Fake<IKeptMethodAnalyzer>(
            static (_, _) => throw new InvalidOperationException("the body was read"))));
        var program = Kept(Body(Edited, StaticTypeObject)) with
        {
            ConstructedMethods = ProgramCollections.Adopt(new Dictionary<string, ManagedMethodBody> { [Other.CanonicalName] = unread }),
            KeptIdentities = new(new Dictionary<string, CliTypeIdentity> { [other.CanonicalName] = other }, new Dictionary<string, FieldInstanceModel>(),
                new Dictionary<string, MethodInstanceModel> { ["gone"] = Other }),
        };

        var names = new KeptIdentityPlanner().Plan(program);

        Assert.Contains(other.CanonicalName, names.Types.Keys);
        Assert.Contains(Unit.CanonicalName, names.Types.Keys);
        Assert.Same(Other, names.Methods["gone"]);
    }
}
