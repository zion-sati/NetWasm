// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;

// Reads the code of the method's definition, where a type parameter is still one. What a call's own signature names is in
// the callee's parameters, so only the types and methods the instructions name count. A method without IL of its own
// builds none.
internal sealed class BuiltDefinitionReader(ICalleeMethodBodyReader bodies) : IBuiltDefinitionReader
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public BuiltDefinitions Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var types = new HashSet<CliTypeIdentity>();
        var methods = new HashSet<EntityKey>();
        var callees = new Dictionary<EntityKey, MethodInstanceModel>();
        if (!method.Definition.HasManagedBody || !_bodies.TryReadMethodBody(method.Definition, out var body)) return new(types, methods, []);
        foreach (var instruction in body.Instructions)
        {
            switch (instruction.Operand)
            {
                case CilOperand.MethodInstance { Value: var callee }:
                    if (callee.MethodArguments.Any(IsBuilt)) methods.Add(callee.Definition.Key);
                    if (callee.MethodArguments.Prepend(callee.DeclaringType).Any(NamesParameter)) callees.TryAdd(callee.Definition.Key, callee);
                    foreach (var type in callee.MethodArguments.Prepend(callee.DeclaringType)) Collect(type, types);
                    break;
                case CilOperand.FieldInstance { Value: var field }:
                    Collect(field.DeclaringType, types);
                    break;
                case CilOperand.TypeIdentity { Value: var type }:
                    Collect(type, types);
                    break;
                case CilOperand.ExactType { Value: var type }:
                    Collect(type, types);
                    break;
            }
        }

        return new(types, methods, callees.Values);
    }

    private static void Collect(CliTypeIdentity type, HashSet<CliTypeIdentity> types)
    {
        if (type.Shape == CliTypeShape.GenericInstantiation && type.TypeArguments.Any(IsBuilt)) types.Add(type.ElementType!);
        foreach (var part in type.Components) Collect(part, types);
    }

    private static bool IsBuilt(CliTypeIdentity type) => !IsParameter(type) && NamesParameter(type);

    private static bool NamesParameter(CliTypeIdentity type) => IsParameter(type) || type.Components.Any(NamesParameter);

    private static bool IsParameter(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter;
}
