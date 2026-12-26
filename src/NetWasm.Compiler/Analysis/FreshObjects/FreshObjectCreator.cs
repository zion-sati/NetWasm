// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// An object is followed when its constructor only stores its arguments and constants to it, so nothing has seen it. One
// newobj gives one followed object: the one it made before, which a slot may still hold, is let go first, as is the one of
// the first newobj in the body while as many are followed as a state keeps. One of a class with a finalizer is not followed:
// desktop .NET keeps it alive up to its last read, and taking that read away would let its finalizer run before.
internal sealed class FreshObjectCreator(
    ICalledMethodResolver calledMethods,
    IConstructorFieldStoreReader constructors,
    IFinalizerResolver finalizers,
    IFreshFieldValueReader values,
    IFreshObjectDropper dropper) : IFreshObjectCreator
{
    // A state's size is bounded, so the time the flow takes grows with the body and not faster.
    internal const int MaximumObjects = 32;

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IConstructorFieldStoreReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IFinalizerResolver _finalizers = finalizers ?? throw new ArgumentNullException(nameof(finalizers));
    private readonly IFreshFieldValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IFreshObjectDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public FreshObjectState Create(FreshObjectMethod method, FreshObjectState state, CilInstruction creation)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(creation);
        if (_calledMethods.Resolve(creation) is not { } constructor)
        {
            state = state.Stack.Values.Aggregate(state, _dropper.Drop);
            return state with { Stack = FreshStack.Empty.Push(null) };
        }
        // While its arguments are still on the stack, an older object among them becomes one not known.
        var created = new FreshValue.Object(creation.Offset);
        state = _dropper.Drop(state, created);
        while (state.Objects.Count >= MaximumObjects) state = _dropper.Drop(state, new FreshValue.Object(state.Objects.Keys.Min()));
        var stack = state.Stack;
        var arguments = new FreshValue?[constructor.Signature.ParameterTypes.Length];
        for (var index = arguments.Length - 1; index >= 0; index--) stack = stack.Pop(out arguments[index]);
        state = state with { Stack = stack };
        if (Stores(constructor) is not { } stores)
        {
            state = arguments.Aggregate(state, _dropper.Drop);
            return state with { Stack = state.Stack.Push(null) };
        }
        var fields = ImmutableDictionary<EntityKey, FreshValue?>.Empty;
        foreach (var store in stores)
        {
            var stored = store.Argument is { } argument ? arguments[argument]
                : store.Constant is { } constant ? new FreshValue.Constant(constant.Operation, constant.Operand)
                : null;
            var kept = _values.Read(method.Body, store.Type, stored);
            if (kept is null) state = _dropper.Drop(state, stored);
            fields = fields.SetItem(store.Field, kept);
        }
        // An object dropped above may be one an earlier store kept.
        fields = fields.SetItems(fields.Where(field => field.Value is FreshValue.Object { Site: var site } && !state.Objects.ContainsKey(site))
            .Select(static field => new KeyValuePair<EntityKey, FreshValue?>(field.Key, null)));
        return state with { Stack = state.Stack.Push(created), Objects = state.Objects.Add(created.Site, fields) };
    }

    private ImmutableArray<ConstructorFieldStore>? Stores(MethodInstanceModel constructor) =>
        constructor.DeclaringType is { IsValueType: false, ContainsGenericParameters: false, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
        !constructor.Signature.ParameterSignatureTypes.Any(static parameter => parameter.ContainsGenericParameters) &&
        _finalizers.Resolve(constructor.DeclaringType) is null
            ? _constructors.Read(constructor)
            : null;
}
