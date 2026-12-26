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
    IAccessedFieldReader fields,
    IFieldAddressUseReader addresses) : IObjectConsumerClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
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
            CilOperation.Call or CilOperation.CallVirtual => Passed(method, consumer, depth, load, exactType),
            _ => null,
        };
    }

    private ObjectArgumentUse? Passed(ObjectReplacementMethod method, int index, int depth, int load, CliTypeIdentity exactType)
    {
        var call = method.Body.Instructions[index];
        if (_calledMethods.Resolve(call) is not { } called) return null;
        var first = depth - called.ArgumentCount;
        // Null where the finder cannot tell which argument it is.
        if (Enumerable.Range(0, called.ArgumentCount).Cast<int?>()
            .FirstOrDefault(position => method.Producers.Find(index, first + position!.Value) == load) is not { } argument)
        {
            return null;
        }
        var reached = call.Operation != CilOperation.CallVirtual || !called.Definition.IsVirtual ? called
            : argument == 0 ? _dispatchTargets.Resolve(called, exactType)?.Method
            : null;
        return reached is { Definition.HasManagedBody: true }
            ? new(ObjectArgumentUseKind.Passed, load, new(index, reached, argument) { ChecksReceiver = call.Operation == CilOperation.CallVirtual && argument != 0 })
            : null;
    }
}
