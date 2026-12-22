// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeBaseLayoutPlannerTests
{
    private readonly NativeStructSource _structs = new();

    [Fact]
    public void AClassInheritsItsBasesLayout()
    {
        var (derived, parent) = (Class("Derived"), Class("Parent"));
        _structs.Bases[derived] = parent;
        var inherited = Layout(8, 4);
        var types = new FixedTypePlanner(inherited);

        Assert.Same(inherited, new NativeBaseLayoutPlanner(_structs, _structs).Plan(derived, Pass(), types));
        Assert.Equal([parent], types.Asked);
    }

    [Fact]
    public void AStructAClassOnObjectAndObjectInheritNothing()
    {
        var derived = Class("Derived");
        _structs.Bases[derived] = AnyObject;
        _structs.Bases[Struct("Point")] = Class("Parent");
        var types = new FixedTypePlanner(null);

        Assert.All(new[] { derived, Struct("Point"), Class("Root") }, type =>
            Assert.Equal((0, 1, 0, false), new NativeBaseLayoutPlanner(_structs, _structs).Plan(type, Pass(), types) is { } layout
                ? (layout.Size, layout.Alignment, layout.Fields.Length, layout.Converts) : default));
        Assert.Empty(types.Asked);
    }

    // Only a base that is read, and has no layout, makes the class one desktop .NET cannot load.
    [Theory]
    [InlineData(CliTypeLayoutKind.Auto, true, true)]
    [InlineData(CliTypeLayoutKind.Sequential, true, false)]
    [InlineData(CliTypeLayoutKind.Auto, false, false)]
    public void ABaseWithoutLayoutMakesTheClassInvalid(CliTypeLayoutKind layout, bool readable, bool invalid)
    {
        var derived = Class("Derived");
        _structs.Bases[derived] = readable ? _structs.Add("Parent", [], layout, valueType: false) : Class("Unknown");
        var pass = Pass();

        Assert.Null(new NativeBaseLayoutPlanner(_structs, _structs).Plan(derived, pass, new FixedTypePlanner(null)));
        Assert.Equal(invalid, pass.InvalidBase);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var planner = new NativeBaseLayoutPlanner(_structs, _structs);
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("type", () => planner.Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => planner.Plan(I4, null!, types));
        Assert.Throws<ArgumentNullException>("types", () => planner.Plan(I4, Pass(), null!));
    }

    [Fact]
    public void AStubReadsNoBaseType()
    {
        Assert.Null(new NoBaseTypes().GetBaseType(Class("Derived")));
        Assert.Throws<ArgumentNullException>("type", () => new NoBaseTypes().GetBaseType(null!));
    }
}
