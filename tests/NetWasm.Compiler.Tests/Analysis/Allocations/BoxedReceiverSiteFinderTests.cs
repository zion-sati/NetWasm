// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static BoxedReceiverFixtures;

public sealed class BoxedReceiverSiteFinderTests
{
    private readonly Environment _environment = new();

    private IBoxedReceiverSiteFinder Finder() => Assert.IsAssignableFrom<IBoxedReceiverSiteFinder>(_environment.Finder());

    [Fact]
    public void ABoxThatOnlyCarriesTheReceiverIsASiteWithItsCastAndCall()
    {
        var site = Assert.Single(Finder().Find(ReceiverBody()));

        Assert.Equal(new BoxedReceiverSite(1, 2, 6, Value), site);
        Assert.Equal([(Value, Shape)], _environment.Relationships.Calls);
    }

    [Fact]
    public void ABoxWithoutACastIsASiteWithoutOne()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(3, CilOperation.CallVirtual, Area),
            I(4, CilOperation.Return));

        Assert.Equal(new BoxedReceiverSite(1, null, 3, Value), Assert.Single(Finder().Find(body)));
    }

    // A callvirt may name its method by definition as well as by instantiation.
    [Fact]
    public void ACallNamingItsMethodByDefinitionIsASiteToo()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(3, CilOperation.CallVirtual, new CilOperand.Entity(Declaration.Key)),
            I(4, CilOperation.Return));

        Assert.Equal(new BoxedReceiverSite(1, null, 3, Value), Assert.Single(Finder().Find(body)));
    }

    [Fact]
    public void EveryBoxInABodyIsFoundInOrder()
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(3, CilOperation.CallVirtual, Area),
            I(4, CilOperation.Pop),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(8, CilOperation.CallVirtual, Area),
            I(9, CilOperation.Return));

        Assert.Equal(
            [new BoxedReceiverSite(1, null, 3, Value), new(6, null, 8, Value)],
            Finder().Find(body));
    }

    [Theory]
    // A cast that can fail, a box read twice or stored, a branch before the call,
    // a call that is a branch target, a non-virtual call, a reference, open or
    // nullable box, an instruction the rule does not follow, a callvirt of a
    // non-virtual method and a method that ends with the box live.
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(12)]
    [InlineData(13)]
    public void LeavesOtherShapesAlone(int shape)
    {
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Value]);
        var boxed = shape switch
        {
            7 => Shape,
            8 => CliTypeIdentity.GenericParameter(true, 0),
            9 => nullable,
            _ => Value,
        };
        CilInstruction[] between = shape switch
        {
            2 => [I(3, CilOperation.Duplicate), I(4, CilOperation.Pop)],
            3 => [I(3, CilOperation.StoreLocal, new CilOperand.Index(0)), I(4, CilOperation.LoadLocal, new CilOperand.Index(0))],
            4 => [I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(4, CilOperation.Branch, new CilOperand.BranchTarget(5))],
            10 => [I(3, CilOperation.LoadFunction, Area), I(4, CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.Void)))],
            _ => [I(3, CilOperation.Nop), I(4, CilOperation.Nop)],
        };
        var nonVirtual = new CilOperand.MethodInstance(new(Declaration with { IsVirtual = false, IsAbstract = false }, Shape, [], AreaSignature));
        var body = shape == 13
            ? Body(
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.Box, new CilOperand.TypeIdentity(boxed)),
                I(2, CilOperation.Branch, new CilOperand.BranchTarget(0)))
            : Body(
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
                I(1, CilOperation.Box, new CilOperand.TypeIdentity(boxed)),
                I(2, CilOperation.CastClass, new CilOperand.TypeIdentity(Shape)),
                .. between,
                shape == 4 ? I(5, CilOperation.Pop) : I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
                I(6, shape == 6 ? CilOperation.Call : CilOperation.CallVirtual, shape == 12 ? nonVirtual : Area),
                shape == 5 ? I(7, CilOperation.Branch, new CilOperand.BranchTarget(6)) : I(7, CilOperation.Return),
            ]);
        var environment = new Environment(assignable: shape != 1);

        Assert.Empty(environment.Finder().Find(body));
    }

    // The box stays where the method leaves its caller a reference into its receiver.
    [Fact]
    public void ACallThatHandsOutAReferenceKeepsItsBox()
    {
        var environment = new Environment(handsOut: true);

        Assert.Empty(environment.Finder().Find(ReceiverBody()));
        Assert.Equal(Declaration, Assert.Single(environment.Asked).Definition);
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        var nullableTypes = new NullableTypeResolver();
        var effects = new StackEffectResolver(_environment);
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverSiteFinder(null!, _environment, nullableTypes, _environment.Relationships, effects, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverSiteFinder(_environment, null!, nullableTypes, _environment.Relationships, effects, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverSiteFinder(_environment, _environment, null!, _environment.Relationships, effects, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverSiteFinder(_environment, _environment, nullableTypes, null!, effects, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverSiteFinder(_environment, _environment, nullableTypes, _environment.Relationships, null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverSiteFinder(_environment, _environment, nullableTypes, _environment.Relationships, effects, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }
}
