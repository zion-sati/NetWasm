// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownArgumentValueReader
{
    // The value the instruction at `producer` pushes, where the compiler knows it.
    KnownValue? Read(KnownValueBody body, int producer);
}

// ldnull is null and ldc.i4 its int32; newobj of a class is an object of exactly that class, and newobj of a delegate
// type over ldftn of a method is a delegate of that type over that method; EqualityComparer<T>.Default and
// Comparer<T>.Default for a closed T are an object of exactly the comparer class CoreLib chooses for T
// (DefaultComparerSelector). A load of an argument the body's own copy fixes reads the definitions that reach it
// (KnownValueBody): the copy's value for the argument on entry, which a copy passes on to its callees, and the value each
// starg stores. They must all be one value. So does a load of a local, where the body was read for its locals. A dup's
// copies are the value it copies, as C# keeps a delegate it caches (CachedDelegateCreationView) or passes on an object it
// initializes.
internal sealed class KnownArgumentValueReader(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods,
    IDefaultComparerSelector comparers) : IKnownArgumentValueReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly IDefaultComparerSelector _comparers = comparers ?? throw new ArgumentNullException(nameof(comparers));

    public KnownValue? Read(KnownValueBody body, int producer)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A dup pushes its input twice, so either copy is the input's value. The input's producer runs before the dup on
        // every path to it (where paths join there is none), so the steps end.
        while (body.Body.Instructions[producer].Operation == CilOperation.Duplicate)
        {
            if (Input(body, body.Body.Instructions[producer].Offset) is not { } source)
            {
                return null;
            }
            producer = source;
        }
        return Value(body, producer);
    }

    private KnownValue? Value(KnownValueBody body, int producer)
    {
        var instruction = body.Body.Instructions[producer];
        return instruction switch
        {
            { Operation: CilOperation.LoadNull } => KnownNull.Instance,
            { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } =>
                new KnownInt32(constant),
            { Operation: CilOperation.NewObject } when _calledMethods.Resolve(instruction) is
            {
                DeclaringType:
                {
                    IsValueType: false,
                    Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation,
                    ContainsGenericParameters: false,
                } type,
            } constructor => (KnownValue?)Delegate(body, instruction, constructor) ?? new KnownExactObject(type),
            { Operation: CilOperation.Call } when
                _calledMethods.Resolve(instruction) is { Definition: { Name: "get_Default", IsStatic: true } } getter &&
                _comparers.Select(getter) is { } comparer => new KnownExactObject(comparer.Type),
            { Operation: CilOperation.LoadArgument or CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var slot } } =>
                Slot(body, producer, slot),
            _ => null,
        };
    }

    // The one value every definition the load reads gives; none where it reads none or two differ.
    private KnownValue? Slot(KnownValueBody body, int load, int slot)
    {
        KnownValue? value = null;
        foreach (var definition in body.DefinitionsOf(load))
        {
            var next = definition == ReachingStores.Entry ? Entered(body, load, slot) : Stored(body, definition);
            if (next is null || value is not null && !value.Equals(next))
            {
                return null;
            }
            value = next;
        }
        return value;
    }

    // The value a slot holds when the method starts: the copy's value for an argument. A local's start is no delegate or
    // object, so a load it reaches has no known value.
    private static KnownValue? Entered(KnownValueBody body, int load, int slot) =>
        body.Body.Instructions[load].Operation == CilOperation.LoadArgument
            ? body.Body.MethodInstance?.KnownArguments?.ValueOf(slot)
            : null;

    // The value the store at the offset stores, read once per body. A store whose input comes back to it through a loop
    // (`p = p`, or two arguments swapped) meets itself being read, which has no value.
    private KnownValue? Stored(KnownValueBody body, int offset)
    {
        if (body.StoredValues.TryGetValue(offset, out var known))
        {
            return known;
        }
        body.StoredValues[offset] = null;
        var value = Input(body, offset) is { } input ? Read(body, input) : null;
        body.StoredValues[offset] = value;
        return value;
    }

    // The producer of the value on top of the stack the instruction at the offset meets (a dup, a store or a delegate's
    // constructor, so there is one); none where no path reaches the instruction, as for a store a fold has yet to drop.
    private static int? Input(KnownValueBody body, int offset) =>
        body.Validated.InstructionEntryStacks.TryGetValue(offset, out var stack)
            ? body.Origins.Producer(offset, stack.Length - 1)
            : null;

    // A delegate constructor takes the target, then the function ldftn loads.
    private KnownDelegateObject? Delegate(KnownValueBody body, CilInstruction creation, MethodInstanceModel constructor) =>
        _delegateMethods.Classify(constructor) == DelegateMethodKind.Constructor &&
        Input(body, creation.Offset) is { } function &&
        body.Body.Instructions[function] is { Operation: CilOperation.LoadFunction } load &&
        _calledMethods.Resolve(load) is { } method
            ? new KnownDelegateObject(constructor.DeclaringType, method)
            : null;
}
