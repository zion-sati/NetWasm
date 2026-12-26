// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

public sealed class UnusedAllocationComposedTests
{
    [Fact]
    public void RemovesAnAllocationThatOnlyFedUnreadLocals()
    {
        // new Owner() stored, copied into an unread local, then a constant.
        var constructor = Constructor(2, Owner, 0);
        var fixture = new Fixture(Constructs(constructor, [I(CilOperation.Nop), .. Chain()], 0));
        var body = Body(
            I(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
            I(CilOperation.Return));

        var result = fixture.Rule().Rewrite(body);

        Assert.All(result.Instructions.Take(4), static instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Return], result.Instructions.Skip(4).Select(static instruction => instruction.Operation));
    }

    [Theory]
    // The constructor's arguments are dropped in place of the object: a call's
    // result is popped, and a constant then disappears too.
    [InlineData(1, false, CilOperation.Pop, CilOperation.Nop)]
    [InlineData(2, false, CilOperation.Pop, CilOperation.Pop)]
    [InlineData(1, true, CilOperation.Nop, CilOperation.Nop)]
    [InlineData(2, true, CilOperation.Nop, CilOperation.Nop)]
    public void DropsTheConstructorArguments(int arguments, bool constant, CilOperation replaced, CilOperation popped)
    {
        var constructor = Constructor(2, Owner, arguments);
        var source = new MethodInstanceModel(Constructor(5, Static, 0).Definition with { Name = "Source", IsStatic = true }, Static, [],
            MethodSignatureModel.Create(CliValueKind.I4));
        var fixture = new Fixture(Constructs(constructor,
            [.. Chain(), Arg(0), Arg(1), I(CilOperation.StoreField, Field)], arguments));
        var body = Body(
            [.. Enumerable.Range(0, arguments).Select(_ => constant
                ? I(CilOperation.LoadInt32, new CilOperand.ConstantI4(7))
                : I(CilOperation.Call, new CilOperand.MethodInstance(source))),
            I(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(CilOperation.Pop),
            I(CilOperation.Return)]);

        var result = fixture.Rule().Rewrite(body);

        Assert.Equal(replaced, result.Instructions[arguments].Operation);
        Assert.Equal(popped, result.Instructions[arguments + 1].Operation);
        Assert.All(result.Instructions.Take(arguments), instruction =>
            Assert.Equal(constant ? CilOperation.Nop : CilOperation.Call, instruction.Operation));
    }

    [Theory]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadNull)]
    [InlineData(CilOperation.Duplicate)]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    public void RemovesPoppedPureValues(CilOperation push)
    {
        var fixture = new Fixture([]);
        var body = Body(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(push, push == CilOperation.LoadArgument ? new CilOperand.Index(0) : new CilOperand.None()),
            I(CilOperation.Pop),
            I(CilOperation.Return));

        var result = fixture.Rule().Rewrite(body);

        Assert.Equal([CilOperation.LoadInt32, CilOperation.Nop, CilOperation.Nop, CilOperation.Return],
            result.Instructions.Select(static instruction => instruction.Operation));
    }

    [Theory]
    // A finalizer, a value type, a constructor with a static store, one with a call that is not a constructor, one that stores the new
    // object into itself, one with a protected region, one without a body,
    // one with a branch, one that leaves a value behind, one that never
    // returns, and a chain deeper than the limit.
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
    [InlineData(11)]
    // A string's constructor is a placeholder for the compiler's construction.
    [InlineData(12)]
    public void KeepsAllocationsWithObservableEffects(int shape)
    {
        var owner = shape switch
        {
            2 => Value,
            12 => CliTypeIdentity.Named(Assembly, "System", "String", false),
            _ => Owner,
        };
        var constructor = Constructor(2, owner, 0, body: shape != 7);
        var other = Constructor(3, Static, 0);
        var helper = new MethodInstanceModel(other.Definition with { Name = "Helper", IsStatic = true }, Static, [], other.Signature);
        ImmutableArray<CilInstruction> body = shape switch
        {
            3 => [.. Chain(), I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(CilOperation.StoreStaticField, Field)],
            4 => [.. Chain(), I(CilOperation.Call, new CilOperand.MethodInstance(helper))],
            5 => [.. Chain(), Arg(0), Arg(0), I(CilOperation.StoreField, Field)],
            8 => [.. Chain(), I(CilOperation.Branch, new CilOperand.BranchTarget(9))],
            9 => [.. Chain(), Arg(0)],
            _ => Chain(),
        };
        var constructors = Constructs(constructor, body, 0, regions: shape == 6, returns: shape != 10);
        if (shape == 11)
        {
            // Each constructor chains to the next, past the depth limit.
            constructors = [.. Enumerable.Range(0, 10).SelectMany(depth =>
                Constructs(Constructor(10 + depth, Owner, 0), depth == 9 ? Chain() : Chain(Constructor(11 + depth, Owner, 0)), 0))];
            constructor = Constructor(10, Owner, 0);
        }
        var fixture = new Fixture(constructors) { Finalizable = shape == 1 };
        var program = Body(
            I(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            I(CilOperation.Pop),
            I(CilOperation.Return));

        Assert.Same(program, fixture.Rule().Rewrite(program));
    }

    [Fact]
    public void ChainedConstructorsMustReceiveTheNewObjectAndPlainArguments()
    {
        // The base constructor is passed another object, or the new object as an argument.
        var chained = Constructor(3, ObjectType, 1);
        foreach (var call in new ImmutableArray<CilInstruction>[]
        {
            [Arg(1), Arg(1), I(CilOperation.Call, new CilOperand.MethodInstance(chained))],
            [Arg(0), Arg(0), I(CilOperation.Call, new CilOperand.MethodInstance(chained))],
            [Arg(0), I(CilOperation.Call, new CilOperand.MethodInstance(chained))],
        })
        {
            var constructor = Constructor(2, Owner, 1);
            var fixture = new Fixture([.. Constructs(constructor, call, 1), .. Constructs(chained, Chain(), 1)]);
            var program = Body(
                I(CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
                I(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
                I(CilOperation.Pop),
                I(CilOperation.Return));

            Assert.Same(program, fixture.Rule().Rewrite(program));
        }
    }

    [Fact]
    public void KeepsReadLocalsAndValuesThatAnotherPathReaches()
    {
        var fixture = new Fixture([]);
        var read = Body(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            I(CilOperation.Pop),
            I(CilOperation.Return));
        var reached = Body(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(CilOperation.Pop),
            I(CilOperation.Pop),
            I(CilOperation.Return),
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)));

        Assert.Equal(CilOperation.StoreLocal, fixture.Rule().Rewrite(read).Instructions[1].Operation);
        var result = fixture.Rule().Rewrite(reached);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Nop, CilOperation.Nop, CilOperation.Pop],
            result.Instructions.Take(4).Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void ValuesBeforeAProtectedRegionBoundaryStay()
    {
        var fixture = new Fixture([]);
        var body = Body(
            I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(CilOperation.Pop),
            I(CilOperation.Nop),
            I(CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 1, 1, 2, 1, null, null),
                new(CilExceptionRegionKind.Filter, 0, 1, 3, 1, null, 3)],
        };

        Assert.Same(body, fixture.Rule().Rewrite(body));
    }

    // Creating an object of a type with an explicit static constructor, or one
    // whose base constructor is such a type's, runs that static constructor, so
    // the allocation stays even when nothing reads it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAllocationThatInitializesItsTypeStays(bool throughBase)
    {
        var baseConstructor = Constructor(31, Owner, 0);
        var constructor = Constructor(30, Owner, 0);
        var fixture = new Fixture([
            .. Constructs(constructor, Chain(throughBase ? baseConstructor : null), 0),
            .. Constructs(baseConstructor, Chain(), 0)])
        {
            Initializing = [(throughBase ? baseConstructor : constructor).Definition.Key],
        };
        var body = Body(I(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)), I(CilOperation.Pop), I(CilOperation.Return));

        Assert.Same(body, fixture.Rule().Rewrite(body));
    }

    [Fact]
    public void ADisabledRuleLeavesTheBody()
    {
        var fixture = new Fixture([]);
        var body = Body(I(CilOperation.LoadNull), I(CilOperation.Pop), I(CilOperation.Return));

        Assert.Same(body, fixture.Rule(enabled: false).Rewrite(body));
    }

    // Four arguments, one of them another object that takes three: the outer object goes, then the inner one, then what
    // was pushed for both, and nothing is left of it.
    [Fact]
    public void AnObjectOfManyArgumentsGoesWithTheOneItWasGiven()
    {
        var inner = Constructor(2, Owner, 3);
        var outer = Constructor(3, Static, 4);
        var fixture = new Fixture([.. Constructs(inner, Chain(), 3), .. Constructs(outer, Chain(), 4)]);
        var one = I(CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
        var body = Body(one, one, one, one, I(CilOperation.NewObject, new CilOperand.MethodInstance(inner)), one, one,
            I(CilOperation.NewObject, new CilOperand.MethodInstance(outer)), I(CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(CilOperation.Return));

        var result = fixture.Rule().Rewrite(body);

        Assert.Equal([CilOperation.Return],
            result.Instructions.Select(static instruction => instruction.Operation).Where(static operation => operation != CilOperation.Nop));
    }

    private static UnusedAllocationEliminator Compose(AllocationWorld world, bool enabled)
    {
        var dropped = new DroppedPushFinder(new DroppedValueClassifier(world, world, new PureConstructorClassifier(world, world, world, world)));
        return new(new UnreadStoreRewriter(), new UnusedPushRewriter(dropped),
            new UnusedConstructionRewriter(dropped, new NonFallthroughEntryFinder()), new NonFallthroughEntryFinder(), enabled);
    }

    private sealed class Fixture(ImmutableArray<(MethodInstanceModel Constructor, CilMethodBody Body)> constructors) :
        AllocationWorld(constructors)
    {
        public UnusedAllocationEliminator Rule(bool enabled = true) => Compose(this, enabled);
    }
}
