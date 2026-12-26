// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;

public sealed class ReadHoistingMethodTests
{
    // A catch handler, a filter and a filter's handler begin with the exception on the stack; a finally does not.
    [Fact]
    public void ACatchAndAFilterAndItsHandlerAreExceptionEntries()
    {
        var body = Body([.. Enumerable.Repeat(Op(CilOperation.Nop), 12), Op(CilOperation.Return)], regions:
        [
            new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, HolderKey, null),
            new(CilExceptionRegionKind.Filter, 2, 1, 4, 1, null, 3),
            new(CilExceptionRegionKind.Finally, 5, 1, 6, 1, null, null),
        ]);

        Assert.True(Method(body).ExceptionEntries.SetEquals([1, 3, 4]));
    }

    [Fact]
    public void TheSlotsAndFieldsWhoseAddressIsTakenAreKnown()
    {
        var method = Method(Body([Local(CilOperation.LoadLocalAddress, 0), Op(CilOperation.Pop), (CilOperation.LoadArgumentAddress,
            new CilOperand.Index(2)), Op(CilOperation.Pop), Arg(0), (CilOperation.LoadFieldAddress, ReadCount.Operand),
            Op(CilOperation.Pop), (CilOperation.LoadStaticFieldAddress, ReadShared.Operand), Op(CilOperation.Pop), Op(CilOperation.Return)]));

        Assert.True(method.Exposed.SetEquals([(false, 0), (true, 2)]));
        Assert.True(method.Addressed.SetEquals([new EntityKey(Fixture, 0x04000001), new EntityKey(Fixture, 0x04000006)]));
    }

    // The skippable instructions of a loop are found once and read from the instruction after its entry jump.
    [Fact]
    public void ALoopsSkippableInstructionsAreFoundOnce()
    {
        var (body, loop) = Loop([Arg(0), ReadCount], [Op(CilOperation.Nop)]);
        var skippable = new Skippable();
        var method = Method(body, skippable: skippable);

        Assert.True(method.Rare(loop, 1));
        Assert.False(method.Rare(loop, 2));
        Assert.Equal(1, skippable.Calls);
        Assert.False(method.Rare(new RoslynLoop(1, 3, 6), 3));
        Assert.Equal(2, skippable.Calls);
    }

    [Fact]
    public void RunsOfTheSameInstructionsCompareAlike()
    {
        var method = Method(Body([Arg(0), ReadCount, Arg(0), ReadCount, Op(CilOperation.Return)]));

        Assert.True(method.SameRuns.Equals((0, 1), (2, 3)));
        Assert.Same(method.SameRuns, method.SameRuns);
    }

    [Fact]
    public void TheMethodKeepsItsBodyLayoutAndFieldEffects()
    {
        var body = Body([Op(CilOperation.Return)]);
        var effects = new FieldLoadEffectsFactory(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, new Facts(), new FieldStorageClassifier(), FieldStoreFixtures.Places(new Facts(), new Facts()), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder())
            .Create(body);

        var method = Method(body, effects);

        Assert.Same(body, method.Body);
        Assert.Same(effects, method.Effects);
        Assert.Equal(body.Instructions, method.Layout.Instructions);
    }

    // An argument has its parameter's type; the local the body gives no type has none.
    [Fact]
    public void ASlotHasItsDeclaredType()
    {
        var method = Method(Body([Op(CilOperation.Return)]));

        Assert.Equal(Holder, method.SlotType((true, 0)));
        Assert.Null(method.SlotType((false, 0)));
    }

    // `this` is the type that declares the method, as its instance names it: a class's instance, a struct's address.
    // A body that names no instance leaves it undeclared, and a static method's first argument is its parameter.
    [Fact]
    public void ThisIsItsMethodsDeclaringType()
    {
        var body = Body([Op(CilOperation.Return)]);
        var instance = body.Method with { IsStatic = false };
        MethodInstanceModel Of(CliTypeIdentity declaring) => new(instance, declaring, [], instance.Signature);

        Assert.Equal(Holder, Method(body with { Method = instance, MethodInstance = Of(Holder) }).SlotType((true, 0)));
        Assert.Equal(CliTypeIdentity.ManagedByReference(Pair),
            Method(body with { Method = instance, MethodInstance = Of(Pair) }).SlotType((true, 0)));
        Assert.Null(Method(body with { Method = instance }).SlotType((true, 0)));
        Assert.Equal(Holder, Method(body with { Method = instance, MethodInstance = Of(Pair) }).SlotType((true, 1)));
        Assert.Equal(Holder, Method(body with { MethodInstance = new(body.Method, Pair, [], body.Method.Signature) }).SlotType((true, 0)));
    }

    [Fact]
    public void AReadIsVolatileAfterTheVolatilePrefix()
    {
        var method = Method(Body([Op(CilOperation.Volatile), ReadShared, Op(CilOperation.Nop), ReadShared, Op(CilOperation.Return)]));

        Assert.True(method.Volatile(1));
        Assert.False(method.Volatile(3));
    }

    [Fact]
    public void TheMethodReadsItsInstructionsPastNops()
    {
        var method = Method(Body([Arg(0), Op(CilOperation.Nop), Op(CilOperation.Nop), ReadCount, Op(CilOperation.Nop)]));

        Assert.Equal(3, method.Sequence.Next(0));
        Assert.Equal(5, method.Sequence.Next(3));
    }

    // Every instruction of the loop after the entry jump: the first rare, the rest not.
    private sealed class Skippable : ISkippableLoopInstructionFinder
    {
        public int Calls { get; private set; }

        public bool[] Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop)
        {
            Calls++;
            return [true, .. new bool[loop.End - loop.Jump - 1]];
        }
    }
}
