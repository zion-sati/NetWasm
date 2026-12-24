// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static BoxedReceiverFixtures;

public sealed class BoxedReceiverCallRewriterTests
{
    [Fact]
    public void ABodyWithoutSitesIsLeftAsItIs()
    {
        var finder = new Sites([]);
        var splicer = new Splicer();
        var body = ReceiverBody();

        Assert.Same(body, Rule(finder, splicer).Rewrite(body));
        Assert.Same(body, Assert.Single(finder.Bodies));
        Assert.Empty(splicer.Calls);
    }

    [Fact]
    public void TheSitesFoundAreSplicedIntoTheBody()
    {
        BoxedReceiverSite[] sites = [new(1, 2, 6, Value)];
        var splicer = new Splicer();
        var body = ReceiverBody();

        var result = Rule(new Sites(sites), splicer).Rewrite(body);

        Assert.Same(splicer.Result, result);
        var (spliced, given) = Assert.Single(splicer.Calls);
        Assert.Same(body, spliced);
        Assert.Same(sites, given);
    }

    // The rule composed of the finder and the splicer: a box that only carries the receiver becomes a copy with a
    // constrained call, and every other shape stays the same body.
    [Fact]
    public void ComposedWithTheRealActorsABoxBecomesACopyWithAConstrainedCall()
    {
        var environment = new Environment();
        var rule = new BoxedReceiverCallRewriter(environment.Finder(), new BoxedReceiverSplicer());

        var result = rule.Rewrite(ReceiverBody());

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.LoadLocalAddress, CilOperation.Nop,
                CilOperation.LoadArgument, CilOperation.LoadInt32, CilOperation.Add, CilOperation.Constrained,
                CilOperation.CallVirtual, CilOperation.BranchIfTrue, CilOperation.Return, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
    }

    // A box of an enum, whose methods System.Enum implements, and of a value type whose method is inherited or a
    // default interface method, takes the constrained call too: ConstrainedCallRewriter binds it to that one method,
    // where callvirt on the box dispatched over every implementing type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnInheritedOrEnumMethodTakesTheConstrainedCallToo(bool isEnum)
    {
        var body = Body(
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
            I(2, CilOperation.CastClass, new CilOperand.TypeIdentity(Shape)),
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(4, CilOperation.CallVirtual, Area),
            I(5, CilOperation.Return));
        var environment = new Environment(
            implementation: isEnum ? Implementation : Implementation with { DeclaringType = ShapeKey },
            isEnum: isEnum);

        var result = new BoxedReceiverCallRewriter(environment.Finder(), new BoxedReceiverSplicer()).Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.LoadLocalAddress, CilOperation.Nop,
                CilOperation.LoadInt32, CilOperation.Constrained, CilOperation.CallVirtual, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.TypeIdentity(Value), result.Instructions[5].Operand);
        Assert.Equal(Area, result.Instructions[6].Operand);
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverCallRewriter(null!, new Splicer()));
        Assert.Throws<ArgumentNullException>(() => new BoxedReceiverCallRewriter(new Sites([]), null!));
        Assert.Throws<ArgumentNullException>(() => Rule(new Sites([]), new Splicer()).Rewrite(null!));
    }

    private static BoxedReceiverCallRewriter Rule(IBoxedReceiverSiteFinder finder, IBoxedReceiverSplicer splicer) =>
        new BoxedReceiverCallRewriter(finder, splicer);

    private sealed class Sites(IReadOnlyList<BoxedReceiverSite> sites) : IBoxedReceiverSiteFinder
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public IReadOnlyList<BoxedReceiverSite> Find(CilMethodBody body)
        {
            Bodies.Add(body);
            return sites;
        }
    }

    private sealed class Splicer : IBoxedReceiverSplicer
    {
        public CilMethodBody Result { get; } = Body(I(0, CilOperation.Return));

        public List<(CilMethodBody Body, IReadOnlyList<BoxedReceiverSite> Sites)> Calls { get; } = [];

        public CilMethodBody Splice(CilMethodBody body, IReadOnlyList<BoxedReceiverSite> sites)
        {
            Calls.Add((body, sites));
            return Result;
        }
    }
}
