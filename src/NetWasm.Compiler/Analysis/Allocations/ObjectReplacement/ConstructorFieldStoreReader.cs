// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// The constructor must only store arguments and constants into the object, after a base constructor that does the same. A
// call of a getter that only returns a constant is that constant.
// None in the chain may trigger type initialization: a type without beforefieldinit runs its static constructor when an
// instance is constructed, and that must still happen.
internal sealed class ConstructorFieldStoreReader(
    ICalleeMethodBodyReader methodBodies,
    ICalledMethodResolver calledMethods,
    IMethodInitializationTriggerClassifier initializationTriggers,
    IAccessedFieldReader fields,
    IReplaceableFieldClassifier replaceable,
    IConstantGetterReader getters) : IConstructorFieldStoreReader
{
    // Constructor chains are short; deeper ones stay allocations.
    private const int MaximumDepth = 8;
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly IAccessedFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IReplaceableFieldClassifier _replaceable = replaceable ?? throw new ArgumentNullException(nameof(replaceable));
    private readonly IConstantGetterReader _getters = getters ?? throw new ArgumentNullException(nameof(getters));

    // A value on the constructor's stack: the new object, an argument or a constant.
    private readonly record struct Pushed(bool Object, int? Argument, CilInstruction? Constant);

    public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        return Read(constructor, 0);
    }

    private ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor, int depth)
    {
        if (depth >= MaximumDepth || !constructor.Definition.HasManagedBody ||
            _initializationTriggers.Classify(constructor.Definition) ||
            !_methodBodies.TryReadMethodBody(constructor, out var body) || !body.ExceptionRegions.IsEmpty)
        {
            return null;
        }
        var stack = new Stack<Pushed>();
        var stores = ImmutableArray.CreateBuilder<ConstructorFieldStore>();
        // A body ends in a control transfer, which must be the constructor's
        // one return; a valid void return leaves nothing on the stack.
        foreach (var instruction in body.Instructions.AsSpan()[..^1])
        {
            switch (instruction)
            {
                case { Operation: CilOperation.Nop }:
                    break;
                case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }:
                    stack.Push(argument == 0 ? new(true, null, null) : new(false, argument - 1, null));
                    break;
                case
                {
                    Operation: CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or
                    CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull
                }:
                    stack.Push(new(false, null, instruction));
                    break;
                // The store converts it again (IFieldLocalStoreBuilder): only a native integer's field takes it.
                case { Operation: CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt } when Widens(instruction, stack):
                    break;
                case { Operation: CilOperation.StoreField } when Stored(instruction, stack) is { } store:
                    stores.Add(store);
                    break;
                case { Operation: CilOperation.Call } when Chained(instruction, stack, depth) is { } chained:
                    stores.AddRange(chained);
                    break;
                case { Operation: CilOperation.Call } when Returned(instruction) is { } constant:
                    stack.Push(new(false, null, constant));
                    break;
                default:
                    return null;
            }
        }
        return body.Instructions[^1].Operation == CilOperation.Return ? stores.ToImmutable() : null;
    }

    // Whether the conversion only makes a native integer of a constant, extending its sign.
    private static bool Widens(CilInstruction conversion, Stack<Pushed> stack) =>
        stack.TryPeek(out var top) && top.Constant is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } &&
        (constant >= 0 || conversion.Operation == CilOperation.ConvertNativeInt);

    // The store of an argument or a constant into the new object, taken off the stack.
    private ConstructorFieldStore? Stored(CilInstruction instruction, Stack<Pushed> stack) =>
        stack.Count == 2 && stack.Pop() is { Object: false } value && stack.Pop().Object &&
        _fields.Read(instruction) is var accessed && _replaceable.Classify(accessed)
            ? new(accessed.Field, accessed.Type, value.Argument, value.Constant)
            : null;

    // The constant a called getter returns.
    private CilInstruction? Returned(CilInstruction instruction) =>
        _calledMethods.Resolve(instruction) is { } getter ? _getters.Read(getter) : null;

    // What a constructor called on the new object stores, in terms of this one's arguments, taken off the stack.
    private IEnumerable<ConstructorFieldStore>? Chained(CilInstruction instruction, Stack<Pushed> stack, int depth)
    {
        if (_calledMethods.Resolve(instruction) is not { Definition: { IsStatic: false, Name: ".ctor" } } chained ||
            stack.Count != chained.ArgumentCount)
        {
            return null;
        }
        var arguments = stack.Reverse().ToArray();
        if (!arguments[0].Object || arguments.Skip(1).Any(static value => value.Object) ||
            Read(chained, depth + 1) is not { } stores)
        {
            return null;
        }
        stack.Clear();
        return stores.Select(store => store.Argument is { } argument
            ? store with { Argument = arguments[argument + 1].Argument, Constant = arguments[argument + 1].Constant }
            : store);
    }
}
