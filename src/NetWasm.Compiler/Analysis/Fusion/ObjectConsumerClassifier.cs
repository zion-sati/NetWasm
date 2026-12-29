// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A field access takes the object as the address it goes through, never as the value it stores, which would escape into
// another object. A virtual call reaches the method the object's exact type gives it, when the object is its receiver;
// one that takes the object as another argument, and a method with no body to inline, are unknown.
internal sealed class ObjectConsumerClassifier(
    ICalledMethodResolver calledMethods,
    IDispatchTargetResolver dispatchTargets,
    IDelegateMethodClassifier delegateMethods,
    IAccessedFieldReader fields,
    IFieldAddressUseReader addresses) : IObjectConsumerClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IFieldAddressUseReader _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public ObjectArgumentUse? Classify(ObjectReplacementMethod method, int load, int consumer, CliTypeIdentity exactType)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(exactType);
        var instruction = method.Body.Instructions[consumer];
        // No path reaches the consumer, so what it takes is not known.
        if (!method.EntryStacks.TryGetValue(instruction.Offset, out var stack)) return null;
        var depth = stack.Length;
        // A volatile or unaligned access stays one, so its object stays an object.
        if (CilPrefixes.FirstOf(method.Body.Instructions, consumer) != consumer) return null;
        return instruction.Operation switch
        {
            CilOperation.LoadField => new(ObjectArgumentUseKind.Field, load),
            CilOperation.StoreField when method.Producers.Find(consumer, depth - 2) == load => new(ObjectArgumentUseKind.Field, load),
            CilOperation.LoadFieldAddress when _addresses.Read(method, consumer, _fields.Read(instruction).Type) is not null =>
                new(ObjectArgumentUseKind.Field, load),
            CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.Pop => new(ObjectArgumentUseKind.Looked, load),
            CilOperation.Return => new(ObjectArgumentUseKind.Returned, load),
            CilOperation.NewObject => Constructed(method, consumer, depth, load),
            CilOperation.Call or CilOperation.CallVirtual => Passed(method, consumer, depth, load, exactType),
            _ => null,
        };
    }

    // A struct is no object to create ahead of its constructor, and the constructors that make the object themselves (a
    // string's, a delegate's, an array's) have no body.
    private ObjectArgumentUse? Constructed(ObjectReplacementMethod method, int index, int depth, int load)
    {
        if (_calledMethods.Resolve(method.Body.Instructions[index]) is not
            { Definition.HasManagedBody: true, DeclaringType.IsValueType: false } constructor)
        {
            return null;
        }
        var count = constructor.Signature.ParameterTypes.Length;
        return Position(method, index, depth - count, count, load) is { } position
            ? new(ObjectArgumentUseKind.Passed, load, new(index, constructor, position + 1) { Constructs = true })
            : null;
    }

    private ObjectArgumentUse? Passed(ObjectReplacementMethod method, int index, int depth, int load, CliTypeIdentity exactType)
    {
        var call = method.Body.Instructions[index];
        if (_calledMethods.Resolve(call) is not { } called ||
            Position(method, index, depth - called.ArgumentCount, called.ArgumentCount, load) is not { } argument)
        {
            return null;
        }
        if (argument == 0 && _delegateMethods.Classify(called) == DelegateMethodKind.Invoke) return new(ObjectArgumentUseKind.Invoked, load);
        var reached = call.Operation != CilOperation.CallVirtual || !called.Definition.IsVirtual ? called
            : argument == 0 ? _dispatchTargets.Resolve(called, exactType)?.Method
            : null;
        return reached is { Definition.HasManagedBody: true }
            ? new(ObjectArgumentUseKind.Passed, load, new(index, reached, argument) { ChecksReceiver = call.Operation == CilOperation.CallVirtual && argument != 0 })
            : null;
    }

    // Which of the values the instruction takes the load is; null where the finder cannot tell.
    private static int? Position(ObjectReplacementMethod method, int index, int first, int count, int load) =>
        Enumerable.Range(0, count).Cast<int?>().FirstOrDefault(position => method.Producers.Find(index, first + position!.Value) == load);
}
