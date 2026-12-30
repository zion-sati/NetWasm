// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.FieldAccessors;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal sealed class SimpleValueTypeAccessorCanonicalizer(
    ICalleeMethodBodyReader methodBodies,
    ICalledMethodResolver calledMethods,
    IFieldAccessorReader accessors,
    AddressTakenValuePromotionPolicy policy,
    IMethodInitializationTriggerClassifier initializationTriggers) :
    ISimpleValueTypeAccessorCanonicalizer
{
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ??
        throw new ArgumentNullException(nameof(methodBodies));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IFieldAccessorReader _accessors = accessors ??
        throw new ArgumentNullException(nameof(accessors));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly AddressTakenValuePromotionPolicy _policy = policy switch
    {
        AddressTakenValuePromotionPolicy.Disabled or
        AddressTakenValuePromotionPolicy.Conservative or
        AddressTakenValuePromotionPolicy.References => policy,
        _ => throw new ArgumentOutOfRangeException(nameof(policy)),
    };

    public CilMethodBody Canonicalize(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (_policy == AddressTakenValuePromotionPolicy.Disabled)
        {
            return body;
        }

        var instructions = body.Instructions.ToArray();
        var changed = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operation != CilOperation.Call ||
                Resolve(instruction) is not { } replacement)
            {
                continue;
            }

            instructions[index] = instruction with
            {
                Operation = replacement.Operation,
                Operand = replacement.Operand,
            };
            changed = true;
        }

        return changed ? body with { Instructions = [.. instructions] } : body;
    }

    private CilInstruction? Resolve(CilInstruction instruction)
    {
        var method = _calledMethods.Resolve(instruction);
        if (method is null ||
            method.Definition.IsStatic ||
            method.Definition.IsVirtual ||
            method.Definition.IsAbstract ||
            !method.Definition.HasManagedBody ||
            _initializationTriggers.Classify(method.Definition) ||
            !method.DeclaringType.IsValueType)
        {
            return null;
        }

        return _methodBodies.TryReadMethodBody(method, out var body) ? _accessors.Read(method, body) : null;
    }
}
