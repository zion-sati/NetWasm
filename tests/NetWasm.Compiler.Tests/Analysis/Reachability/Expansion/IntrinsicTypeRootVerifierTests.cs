// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class IntrinsicTypeRootVerifierTests
{
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Assembly, "Test", "Box", isValueType: false);

    private static void Verify(RuntimeIntrinsicTypeRootPlan fresh) =>
        new IntrinsicTypeRootVerifier(new RootPlanner(fresh), new Reached(Box))
            .Verify(new ExpansionSession().Session, RuntimeIntrinsicTypeRootPlan.Empty);

    [Fact]
    public void AcceptsRootsAFreshPlanAlsoGives() => Verify(new([], []));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void RejectsRootsAFreshPlanDoesNotGive(int differing)
    {
        var fresh = differing switch
        {
            0 => new RuntimeIntrinsicTypeRootPlan([Box], []),
            1 => new([], [Box]),
            2 => new([], []) { InitializedTypes = [Box] },
            3 => new([], []) { UninitializedObjectTypes = [Box] },
            4 => new([], []) { StructMarshallingTypes = [Box] },
            5 => new([], []) { StructMarshallingFieldNames = true },
            _ => new RuntimeIntrinsicTypeRootPlan([], []) { StructMarshallingConstructors = true },
        };

        Assert.Throws<InvalidOperationException>(() => Verify(fresh));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new IntrinsicTypeRootVerifier(null!, new Reached()));
        Assert.Throws<ArgumentNullException>(() => new IntrinsicTypeRootVerifier(new RootPlanner(RuntimeIntrinsicTypeRootPlan.Empty), null!));
    }
}
