// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeStubReferenceFieldPlannerTests
{
    private readonly FixedFieldPlanner _strings = new(new PlannedNativeField(new(Field(Text), Text, 0, 4, null, null), 4));
    private readonly FixedFieldPlanner _delegates = new(null);

    private NativeStubReferenceFieldPlanner Planner() => new(_strings, _delegates);

    [Fact]
    public void AStringGoesToItsPlannerAndTheRestToTheDelegates()
    {
        var types = new FixedTypePlanner(null);

        Assert.NotNull(Planner().Plan(Declared(Text), Pass(), types));
        Assert.Null(Planner().Plan(Declared(Class("Handler")), Pass(), types));
        Assert.Equal(Text, Assert.Single(_strings.Asked).Type);
        Assert.Equal(Class("Handler"), Assert.Single(_delegates.Asked).Type);
    }

    [Fact]
    public void ItsPlannersAndTheFieldAreRequired()
    {
        Assert.Throws<ArgumentNullException>("strings", () => new NativeStubReferenceFieldPlanner(null!, _delegates));
        Assert.Throws<ArgumentNullException>("delegates", () => new NativeStubReferenceFieldPlanner(_strings, null!));
        Assert.Throws<ArgumentNullException>("field", () => Planner().Plan(null!, Pass(), new FixedTypePlanner(null)));
    }
}
