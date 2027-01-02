// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeReferenceFieldPlannerTests
{
    private readonly FixedFieldPlanner _strings = new(null);
    private readonly FixedFieldPlanner _arrays = new(null);
    private readonly FixedFieldPlanner _classes = new(null);

    private NativeReferenceFieldPlanner Planner() => new(_strings, _arrays, _classes);

    [Fact]
    public void EachKindGoesToItsPlanner()
    {
        var pass = Pass();
        var array = CliTypeIdentity.SzArray(I4);
        var genericClass = CliTypeIdentity.GenericInstantiation(Class("Generic`1"), [I4]);
        var genericStruct = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new("Structs"), "", "Pair`1", isValueType: true), [I4]);
        foreach (var type in new[] { Text, array, Class("Thing"), genericClass, genericStruct, CliTypeIdentity.Array(I4, 2) })
            Assert.Null(Planner().Plan(Declared(type), pass, new FixedTypePlanner(null)));

        Assert.False(pass.Rejected);
        Assert.Equal([Text], _strings.Asked.Select(field => field.Type));
        Assert.Equal([array], _arrays.Asked.Select(field => field.Type));
        Assert.Equal([Class("Thing"), genericClass], _classes.Asked.Select(field => field.Type));
    }

    [Fact]
    public void AnObjectIsRejected()
    {
        var pass = Pass();

        Assert.Null(Planner().Plan(Declared(AnyObject), pass, new FixedTypePlanner(null)));
        Assert.True(pass.Rejected);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("field", () => Planner().Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => Planner().Plan(Declared(I4), null!, types));
    }
}
