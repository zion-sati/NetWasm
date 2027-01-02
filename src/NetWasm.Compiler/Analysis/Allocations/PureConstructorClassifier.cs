// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations;

// A constructor that only stores constants and arguments into the new object, after a base constructor that does the same,
// of a type whose construction does not run its static constructor. A call of a getter that only returns a constant is that
// constant. A string's constructors are placeholders: the compiler builds the string and checks the arguments, so a
// discarded one still runs.
internal sealed class PureConstructorClassifier(
    ICalleeMethodBodyReader methodBodies,
    ICalledMethodResolver calledMethods,
    IMethodInitializationTriggerClassifier initializationTriggers,
    IConstantGetterReader getters) : IPureConstructorClassifier
{
    // Constructor chains are short; deeper ones stay allocations.
    private const int MaximumConstructorDepth = 8;

    private static readonly CliTypeIdentity StringType =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly IConstantGetterReader _getters = getters ?? throw new ArgumentNullException(nameof(getters));
    private readonly ConcurrentDictionary<string, bool> _pure = new(StringComparer.Ordinal);

    public bool Classify(MethodInstanceModel constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        return IsPure(constructor, 0);
    }

    private bool IsPure(MethodInstanceModel constructor, int depth) =>
        depth < MaximumConstructorDepth && constructor.Definition.HasManagedBody &&
        !constructor.DeclaringType.Equals(StringType) &&
        !_initializationTriggers.Classify(constructor.Definition) &&
        _pure.GetOrAdd(constructor.CanonicalName, _ => StoresOnlyIntoItself(constructor, depth));

    private bool StoresOnlyIntoItself(MethodInstanceModel constructor, int depth)
    {
        if (!_methodBodies.TryReadMethodBody(constructor, out var body) || !body.ExceptionRegions.IsEmpty)
        {
            return false;
        }
        // True for the new object, false for any other value.
        var stack = new Stack<bool>();
        foreach (var instruction in body.Instructions)
        {
            switch (instruction)
            {
                case { Operation: CilOperation.Nop }:
                    break;
                case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument }:
                    stack.Push(argument.Value == 0);
                    break;
                case
                {
                    Operation: CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or
                    CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull
                }:
                    stack.Push(false);
                    break;
                case { Operation: CilOperation.StoreField } when stack.Count >= 2 && !stack.Pop() && stack.Pop():
                    break;
                case { Operation: CilOperation.Call } when
                    _calledMethods.Resolve(instruction) is { Definition: { IsStatic: false, Name: ".ctor" } } chained &&
                    stack.Count == chained.ArgumentCount &&
                    stack.Take(chained.Signature.ParameterTypes.Length).All(static value => !value) &&
                    stack.Last() && IsPure(chained, depth + 1):
                    stack.Clear();
                    break;
                case { Operation: CilOperation.Call } when
                    _calledMethods.Resolve(instruction) is { } getter && _getters.Read(getter) is not null:
                    stack.Push(false);
                    break;
                case { Operation: CilOperation.Return } when stack.Count == 0:
                    return true;
                default:
                    return false;
            }
        }
        return false;
    }
}
