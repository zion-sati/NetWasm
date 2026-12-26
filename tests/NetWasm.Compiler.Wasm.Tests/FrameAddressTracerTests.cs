// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// An address of a local (ldloca) or an argument (ldarga) escapes when an instruction lets it (as the use classifier
// says), when an instruction whose stack effect is unknown meets it, or when its block ends with it still on the stack;
// reads, drops, writes through it, dup and ldflda keep it. Escaping slots are kept per kind and index. Each read or
// write through an address that is still known names the ldloca or ldarga that took it.
public sealed class FrameAddressTracerTests
{
    private static readonly AssemblyIdentity Assembly = new("FrameAddressTracerUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true);
    private static readonly FieldInstanceModel F =
        new(new(new(Assembly, 0x04000001), new(Assembly, 0x02000003), "F", CliValueKind.I4, false), Int32, Int32);

    [Theory]
    [InlineData("read through")]
    [InlineData("read whole")]
    [InlineData("popped")]
    [InlineData("cleared")]
    [InlineData("field written")]
    [InlineData("stored whole")]
    [InlineData("field address written")]
    [InlineData("copied and popped")]
    [InlineData("argument field written")]
    public void AnAddressUsedInItsBlockDoesNotEscape(string shape)
    {
        var trace = Tracer().Trace(StackWalkMethods.Method(Shape(shape)));

        Assert.Empty(trace.Escaping.Locals);
        Assert.Empty(trace.Escaping.Arguments);
    }

    [Theory]
    [InlineData("passed to a call", 0, -1)]
    [InlineData("stored to a local", 0, -1)]
    [InlineData("stored as a value", 0, -1)]
    [InlineData("added to", 0, -1)]
    [InlineData("returned", 0, -1)]
    [InlineData("argument passed to a call", -1, 0)]
    public void AnAddressTakenAnyOtherWayEscapes(string shape, int local, int argument)
    {
        var trace = Tracer().Trace(StackWalkMethods.Method(Shape(shape)));

        Assert.Equal(local < 0 ? [] : [local], trace.Escaping.Locals);
        Assert.Equal(argument < 0 ? [] : [argument], trace.Escaping.Arguments);
    }

    [Theory]
    [InlineData("read through", CilOperation.LoadField)]
    [InlineData("read whole", CilOperation.LoadObject)]
    [InlineData("cleared", CilOperation.InitializeObject)]
    [InlineData("field written", CilOperation.StoreField)]
    [InlineData("stored whole", CilOperation.StoreObject)]
    [InlineData("field address written", CilOperation.StoreField)]
    [InlineData("argument field written", CilOperation.StoreField)]
    [InlineData("read through a copy", CilOperation.LoadObject)]
    [InlineData("read beneath a sum", CilOperation.LoadObject)]
    [InlineData("stored as a value", CilOperation.StoreObject)]
    public void AnAccessThroughAnAddressNamesTheInstructionThatTookIt(string shape, CilOperation operation)
    {
        var method = StackWalkMethods.Method(Shape(shape));

        var (offset, address) = Assert.Single(Tracer().Trace(method).Accesses);

        Assert.Equal(operation, method.Header.Instructions.Single(instruction => instruction.Offset == offset).Operation);
        Assert.Same(method.Header.Instructions[0], address);
    }

    // What an addition leaves is no slot's address, though a slot's address went into it.
    [Theory]
    [InlineData("popped")]
    [InlineData("copied and popped")]
    [InlineData("passed to a call")]
    [InlineData("read through a sum")]
    public void NothingElseIsAnAccess(string shape) =>
        Assert.Empty(Tracer().Trace(StackWalkMethods.Method(Shape(shape))).Accesses);

    [Fact]
    public void AnAddressLeftOnTheStackAtItsBlocksEndEscapes()
    {
        var trace = Tracer().Trace(StackWalkMethods.Method(
            [I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(2))],
            [I(0, CilOperation.Pop)]));

        Assert.Equal([2], trace.Escaping.Locals);
    }

    // An unreachable instruction (no entry stack) is not followed: its address is never taken, and the walk restarts
    // after it, so an address taken before the gap escapes.
    [Fact]
    public void UnreachableCodeTakesNoAddressAndBreaksTheWalk()
    {
        var method = StackWalkMethods.Method(
        [
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(1)),
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(2)),
            I(0, CilOperation.Pop),
            I(0, CilOperation.Pop),
        ]);
        method = method with { InstructionEntryStacks = method.InstructionEntryStacks.Remove(1).Remove(2) };

        var trace = Tracer().Trace(method);

        Assert.Equal([1], trace.Escaping.Locals);
    }

    // An instruction taking more values than its stack holds ends the walk, as an unknown one does: every address on the
    // stack escapes.
    [Fact]
    public void AnInstructionTakingMoreThanTheStackHoldsLetsEveryAddressEscape()
    {
        var trace = Tracer().Trace(StackWalkMethods.Method(
        [
            I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(2)),
            I(0, CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair)),
        ]));

        Assert.Equal([2], trace.Escaping.Locals);
    }

    [Fact]
    public void LocalsAndArgumentsAreAskedApart()
    {
        var found = new EscapingSlots([2], [1]);

        foreach (var access in new[] { CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.LoadLocalAddress })
        {
            Assert.True(found.Contains(I(0, access, new CilOperand.Index(2))));
            Assert.False(found.Contains(I(0, access, new CilOperand.Index(1))));
        }
        foreach (var access in new[] { CilOperation.LoadArgument, CilOperation.StoreArgument, CilOperation.LoadArgumentAddress })
        {
            Assert.True(found.Contains(I(0, access, new CilOperand.Index(1))));
            Assert.False(found.Contains(I(0, access, new CilOperand.Index(2))));
        }
        Assert.Throws<ArgumentException>(() => found.Contains(I(0, CilOperation.LoadNull)));
    }

    [Fact]
    public void RequiresItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new FrameAddressTracer(null!, Effects()));
        Assert.Throws<ArgumentNullException>(() => new FrameAddressTracer(new FrameAddressUseClassifier(), null!));
        Assert.Throws<ArgumentNullException>(() => Tracer().Trace(null!));
    }

    private static ImmutableArray<CilInstruction> Shape(string shape)
    {
        var take = new MethodInstanceModel(
            new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000002), "Take", true,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Int32]), 1),
            CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false), [],
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Int32]));
        var local = I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(0));
        var one = I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
        return shape switch
        {
            "read through" => [local, I(0, CilOperation.LoadField, new CilOperand.FieldInstance(F)), I(0, CilOperation.Pop)],
            "read whole" => [local, I(0, CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)), I(0, CilOperation.Pop)],
            "popped" => [local, I(0, CilOperation.Pop)],
            "cleared" => [local, I(0, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair))],
            "field written" => [local, one, I(0, CilOperation.StoreField, new CilOperand.FieldInstance(F))],
            "stored whole" => [local, I(0, CilOperation.LoadLocal, new CilOperand.Index(1)),
                I(0, CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair))],
            "field address written" => [local, I(0, CilOperation.LoadFieldAddress, new CilOperand.FieldInstance(F)), one,
                I(0, CilOperation.StoreField, new CilOperand.FieldInstance(F))],
            "copied and popped" => [local, I(0, CilOperation.Duplicate), I(0, CilOperation.Pop), I(0, CilOperation.Pop)],
            "read through a copy" => [local, I(0, CilOperation.Duplicate),
                I(0, CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)), I(0, CilOperation.Pop), I(0, CilOperation.Pop)],
            "read beneath a sum" => [local, one, one, I(0, CilOperation.Add), I(0, CilOperation.Pop),
                I(0, CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)), I(0, CilOperation.Pop)],
            "read through a sum" => [local, one, I(0, CilOperation.Add),
                I(0, CilOperation.LoadObject, new CilOperand.TypeIdentity(Pair)), I(0, CilOperation.Pop)],
            "argument field written" => [I(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), one,
                I(0, CilOperation.StoreField, new CilOperand.FieldInstance(F))],
            "passed to a call" => [local, I(0, CilOperation.Call, new CilOperand.MethodInstance(take))],
            "stored to a local" => [local, I(0, CilOperation.StoreLocal, new CilOperand.Index(1))],
            "stored as a value" => [I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), local,
                I(0, CilOperation.StoreObject, new CilOperand.TypeIdentity(Pair))],
            "added to" => [local, one, I(0, CilOperation.Add), I(0, CilOperation.Pop)],
            "returned" => [local, I(0, CilOperation.Return)],
            "argument passed to a call" => [I(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                I(0, CilOperation.Call, new CilOperand.MethodInstance(take))],
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
    }

    private static FrameAddressTracer Tracer() => new(new FrameAddressUseClassifier(), Effects());

    // Every call here names its method by instance, so no method is looked up.
    private static InstructionStackEffectResolver Effects() => new(new NoMethods());

    private sealed class NoMethods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException("No method was expected.");
    }
}
