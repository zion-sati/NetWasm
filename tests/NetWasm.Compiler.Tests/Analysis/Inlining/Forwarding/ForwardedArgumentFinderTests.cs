// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.ArgumentUses;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Forwarding;

// The caller has arguments (int, Point) and locals (int, Point); the callee takes one or two of them.
public sealed class ForwardedArgumentFinderTests
{
    private static readonly CliTypeIdentity Address = CliTypeIdentity.ManagedByReference(Point);

    // <push>; <between>; call Callee(parameter); ret
    [Theory]
    [InlineData("LoadLocal", 0, "int", true)]
    [InlineData("LoadLocal", 1, "Point", true)]
    [InlineData("LoadLocal", 0, "Point", false)]
    [InlineData("LoadArgument", 0, "int", true)]
    [InlineData("LoadArgument", 1, "int", false)]
    [InlineData("LoadLocalAddress", 1, "ref Point", true)]
    [InlineData("LoadArgumentAddress", 1, "ref Point", true)]
    [InlineData("LoadLocalAddress", 0, "ref Point", false)]
    [InlineData("LoadLocalAddress", 1, "Point", false)]
    [InlineData("LoadLocalAddress", 9, "ref Point", false)]
    [InlineData("LoadInt32", 0, "int", false)]
    public void AParameterReadsTheCallersSlotOfItsOwnType(string push, int index, string parameter, bool forwarded)
    {
        var caller = Call(push, index, parameter);

        var found = new ForwardedArgumentFinder(new GivenArgumentWrites(), new Replaced()).Find(
            InliningShapes.Caller(caller), 2, Callee(parameter), isReceiverBound: false, instance: null);

        Assert.Equal(forwarded ? [new(0, caller.Body.Instructions[0])] : [], found);
    }

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("replaced", false)]
    [InlineData("exposed", false)]
    [InlineData("another slot exposed", true)]
    [InlineData("instance", false)]
    [InlineData("another instance", true)]
    [InlineData("stored between", false)]
    [InlineData("another local stored between", true)]
    [InlineData("argument stored between", true)]
    [InlineData("entered", false)]
    public void ASlotThatMayChangeIsSpilled(string why, bool forwarded)
    {
        var between = why switch
        {
            "stored between" => (CilOperation.StoreLocal, 0),
            "another local stored between" => (CilOperation.StoreLocal, 1),
            "argument stored between" => (CilOperation.StoreArgument, 0),
            _ => (CilOperation.Nop, 0),
        };
        var producers = Call("LoadLocal", 0, "int", between, why == "entered" ? 1 : 0);
        (bool, int)[] exposed = why switch
        {
            "exposed" => [(false, 0)],
            "another slot exposed" => [(true, 0), (false, 1)],
            _ => [],
        };

        var found = new ForwardedArgumentFinder(new GivenArgumentWrites(), why == "replaced" ? new Replaced(0) : new Replaced()).Find(
            InliningShapes.Caller(producers, exposed), 2, Callee("int"), isReceiverBound: false,
            instance: why switch { "instance" => 0, "another instance" => 1, _ => null });

        Assert.Equal(forwarded, found.ContainsKey(0));
    }

    // An argument of the instance's index is another slot.
    [Fact]
    public void TheInstancesLocalIsNotTheArgumentOfItsNumber() =>
        Assert.Single(new ForwardedArgumentFinder(new GivenArgumentWrites(), new Replaced()).Find(
            InliningShapes.Caller(Call("LoadArgument", 0, "int")), 2, Callee("int"), isReceiverBound: false, instance: 0));

    [Fact]
    public void AnAddressAWrittenParameterReceivesIsSpilled() =>
        Assert.Empty(new ForwardedArgumentFinder(new GivenArgumentWrites(0), new Replaced()).Find(
            InliningShapes.Caller(Call("LoadLocalAddress", 1, "ref Point")), 2, Callee("ref Point"), false, null));

    // A constructor's instance is not on newobj's stack, and a receiver already bound is not looked at again.
    [Theory]
    [InlineData("NewObject", true, new[] { 1 })]
    [InlineData("NewObject", false, new[] { 1 })]
    [InlineData("Call", true, new[] { 1 })]
    [InlineData("Call", false, new[] { 0, 1 })]
    public void TheReceiverIsForwardedOnlyWhereItIsNotBound(string operation, bool bound, int[] expected)
    {
        var isCall = operation == "Call";
        var method = Instance(".ctor", false, Integer);
        var body = Body([Integer, Point],
        [
            isCall ? I(0, CilOperation.LoadLocalAddress, Local(1)) : I(0, CilOperation.Nop), I(1, CilOperation.LoadLocal, Local(0)),
            I(2, Enum.Parse<CilOperation>(operation), Of(method)), I(3, CilOperation.Return),
        ]);
        var producers = isCall
            ? Producers(body, [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.I4])
            : Producers(body, [], [], [CliValueKind.I4]);

        var found = new ForwardedArgumentFinder(new GivenArgumentWrites(), new Replaced()).Find(
            InliningShapes.Caller(producers), 2, Plan(method, Body([], [I(0, CilOperation.Return)])), bound, null);

        Assert.Equal(expected, found.Keys.Order());
    }

    [Fact]
    public void AStackThatIsUnknownOrTooShortForwardsNothing()
    {
        var finder = new ForwardedArgumentFinder(new GivenArgumentWrites(), new Replaced());
        var body = Call("LoadLocal", 0, "int").Body;
        Assert.Empty(finder.Find(InliningShapes.Caller(Producers(body)), 2, Callee("int"), false, null));
        Assert.Empty(finder.Find(InliningShapes.Caller(Producers(body, [], [], [])), 2, Callee("int"), false, null));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, 2, Callee("int"), false, null));
        Assert.Throws<ArgumentNullException>(() => finder.Find(InliningShapes.Caller(Producers(body)), 2, null!, false, null));
    }

    private static NetWasm.Compiler.Analysis.StackSlotProducers Call(
        string push, int index, string parameter, (CilOperation Operation, int Index)? between = null, int branch = 0)
    {
        var operation = Enum.Parse<CilOperation>(push);
        var body = Body([Integer, Point],
        [
            I(0, operation, operation == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(1) : Local(index)),
            between is { Operation: not CilOperation.Nop } store ? I(1, store.Operation, Local(store.Index)) : I(1, CilOperation.Nop),
            I(2, CilOperation.Call, Of(Callee(parameter).Method)), I(3, CilOperation.Branch, Target(branch)),
        ]);
        CliValueKind[] stack = [Parameter(parameter).StackKind];
        // A value to store lies above the argument.
        return Producers(body, [], between is null or { Operation: CilOperation.Nop } ? stack : [.. stack, CliValueKind.I4], stack);
    }

    private static ManagedInliningPlan Callee(string parameter) =>
        Plan(Instance("Callee", true, Parameter(parameter)), Body([], [I(0, CilOperation.Return)]));

    private static CliTypeIdentity Parameter(string name) => name switch { "int" => Integer, "Point" => Point, _ => Address };

    private sealed class Replaced(params int[] replaced) : IArgumentReplacementDecider
    {
        public bool IsReplaced(CilMethodBody body, int argument) => replaced.Contains(argument);
    }
}
