// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class RetypedCarrierFinderTests
{
    private static readonly StructFieldUseReader Uses = new(Graphs, new StackEffectResolver(Called), Called, Fields, Parts, new ReversePostorderPlacer());

    // Its arguments are a View&, an int&, a Pair&, a pointer and a View.
    private static readonly MethodInstanceModel Of = Method(1, Void, [To(View), To(Int32), To(Pair), Native, View]);
    private static readonly MethodInstanceModel TakesView = Method(2, Void, [To(View)]);
    private static readonly MethodInstanceModel TakesNumber = Method(3, Void, [To(Native)]);
    private static readonly MethodInstanceModel GivesView = Method(4, To(View), []);
    private static readonly MethodInstanceModel GivesNumber = Method(5, To(Int32), []);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ARefStructsMemoryTakenAsAnotherTypeIsFound(string shape)
    {
        var (write, expected) = Cases[shape];

        Assert.Equal(expected, Retyped.Finds(Of, BodyOf(Of, code => write(code).Op(CilOperation.Return))));
    }

    // A reference local, or an argument, that is the address of a ref struct.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatAReferenceLocalAddressesIsFollowed(bool asANumber)
    {
        var body = BodyOf(Of, code => code.Argument(0).Set(AddressLocal).Get(AddressLocal).Typed(CilOperation.LoadObject, asANumber ? Native : View)
            .Drop().Op(CilOperation.Return)) with
        { LocalSignatureTypes = [To(View), View, Native, Int32, Pair] };
        var read = body with { Instructions = body.Instructions[2..] };

        Assert.Equal(asANumber, Retyped.Finds(Of, read));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new RetypedCarrierFinder(null!, ArgumentTypes, Uses, Fields, Called));
        Assert.Throws<ArgumentNullException>(() => new RetypedCarrierFinder(Carriers, null!, Uses, Fields, Called));
        Assert.Throws<ArgumentNullException>(() => new RetypedCarrierFinder(Carriers, ArgumentTypes, null!, Fields, Called));
        Assert.Throws<ArgumentNullException>(() => new RetypedCarrierFinder(Carriers, ArgumentTypes, Uses, null!, Called));
        Assert.Throws<ArgumentNullException>(() => new RetypedCarrierFinder(Carriers, ArgumentTypes, Uses, Fields, null!));
        Assert.Throws<ArgumentNullException>(() => Retyped.Finds(null!, BodyOf(Of, static code => code.Op(CilOperation.Return))));
        Assert.Throws<ArgumentNullException>(() => Retyped.Finds(Of, null!));
    }

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, bool Expected)> Cases = new()
    {
        ["its own field"] = (static code => code.Of(ViewLocal).Op(CilOperation.LoadField, Length).Drop(), false),
        ["read whole"] = (static code => code.Argument(0).Typed(CilOperation.LoadObject, View).Drop(), false),
        ["given as itself"] = (static code => code.Of(ViewLocal).Call(TakesView).Argument(0).Call(TakesView), false),
        ["a field's field"] = (static code => code.Of(PairLocal).Op(CilOperation.LoadFieldAddress, Left).Op(CilOperation.LoadField, Length).Drop(), false),
        ["a number's target"] = (static code => code.Argument(1).Typed(CilOperation.LoadObject, Int32).Drop(), false),
        ["a pointer's target"] = (static code => code.Argument(3).Typed(CilOperation.LoadObject, Int32).Drop(), false),
        ["a call's address of a number"] = (static code => code.Call(GivesNumber).Typed(CilOperation.LoadObject, Int32).Drop(), false),
        ["a local as a number"] = (static code => code.Of(ViewLocal).Typed(CilOperation.LoadObject, Native).Drop(), true),
        ["behind a copy and a prefix"] = (static code => code.Of(ViewLocal).Op(CilOperation.Duplicate).Op(CilOperation.Volatile)
            .Typed(CilOperation.LoadObject, Native).Drop().Drop(), true),
        ["an argument's target as a number"] = (static code => code.Argument(0).Typed(CilOperation.LoadObject, Int32).Drop(), true),
        ["an argument's own memory"] = (static code => code.Local(CilOperation.LoadArgumentAddress, 4).Typed(CilOperation.LoadObject, Native).Drop(), true),
        ["a reference's own memory"] = (static code => code.Local(CilOperation.LoadArgumentAddress, 1).Typed(CilOperation.LoadObject, Native).Drop(), true),
        ["a reference local's own memory"] = (static code => code.Of(AddressLocal).Typed(CilOperation.LoadObject, Native).Drop(), true),
        ["a field as a number"] = (static code => code.Argument(2).Op(CilOperation.LoadFieldAddress, Left).Typed(CilOperation.LoadObject, Int32).Drop(), true),
        ["copied as a number"] = (static code => code.Argument(3).Of(ViewLocal).Typed(CilOperation.CopyObject, Native), true),
        ["a field of another type"] = (static code => code.Of(ViewLocal).Op(CilOperation.LoadField, Number).Drop(), true),
        ["given as a number"] = (static code => code.Of(ViewLocal).Call(TakesNumber), true),
        ["at an offset"] = (static code => code.Of(ViewLocal).Int(4).Op(CilOperation.Add).Drop(), true),
        ["put in a local"] = (static code => code.Of(ViewLocal).Set(AddressLocal), true),
        ["left by one of two paths that join"] = (static code => code.Int(1).Branch(CilOperation.BranchIfTrue, "other").Of(ViewLocal)
            .Branch(CilOperation.Branch, "on").Label("other").Int(0).Label("on").Drop(), true),
        ["left by both paths that join"] = (static code => code.Of(ViewLocal).Int(1).Branch(CilOperation.BranchIfTrue, "on").Int(0).Drop()
            .Label("on").Drop(), false),
        ["left by both paths, then taken as a number"] = (static code => code.Of(ViewLocal).Int(1).Branch(CilOperation.BranchIfTrue, "on")
            .Int(0).Drop().Label("on").Call(TakesNumber), true),
        ["past a branch, as itself"] = (static code => code.Of(ViewLocal).Int(1).Branch(CilOperation.BranchIfTrue, "on").Label("on")
            .Op(CilOperation.LoadField, Length).Drop(), false),
        ["a call's address of one"] = (static code => code.Call(GivesView).Drop(), true),
        ["a call nobody knows"] = (static code => code.Op(CilOperation.Call, new CilOperand.Entity(new(new("fixture"), 0x0a000001))), true),
        ["one read from memory"] = (static code => code.Argument(3).Typed(CilOperation.LoadObject, To(View)).Drop(), true),
    };
}
