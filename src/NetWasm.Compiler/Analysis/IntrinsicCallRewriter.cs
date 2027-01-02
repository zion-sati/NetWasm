// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal sealed class IntrinsicCallRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    INullableTypeResolver nullableTypes,
    IConstrainedCallBoxer boxer) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IConstrainedCallBoxer _boxer = boxer ?? throw new ArgumentNullException(nameof(boxer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        var instructions = body.Instructions.ToArray();
        var changed = false;
        var boxed = new List<BoxedConstrainedCall>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var call = instructions[index];
            if (call.Operation is not (CilOperation.Call or CilOperation.CallVirtual))
            {
                continue;
            }
            var target = _calledMethods.Resolve(call);
            if (target is null)
            {
                continue;
            }
            var replacement = (_symbols.Format(target.Definition.DeclaringType),
                target.Definition.Name) switch
            {
                ("System.Type", "GetTypeFromHandle" or "GetTypeFromSemanticId") =>
                    CilOperation.MaterializeType,
                ("System.Type", "InternalGetFacts") when IsTypeFactsLookup(target) =>
                    CilOperation.GetTypeFacts,
                ("System.Reflection.MethodBase", "GetMethodFromHandle") =>
                    CilOperation.MaterializeMethod,
                ("System.Reflection.FieldInfo", "GetFieldFromHandle") =>
                    CilOperation.MaterializeField,
                ("System.Object", "GetType") => CilOperation.GetObjectType,
                _ => (CilOperation?)null,
            };
            if (replacement is null)
            {
                continue;
            }
            // A constrained GetType becomes GetObjectType of the constrained type, which takes the prefix's managed
            // pointer itself: the prefix goes, as ConstrainedCallRewriter drops it, so the next call does not take it.
            var constrained = replacement == CilOperation.GetObjectType && index > 0 &&
                instructions[index - 1] is { Operation: CilOperation.Constrained, Operand: CilOperand.TypeIdentity prefix }
                    ? prefix
                    : null;
            if (constrained is not null && _nullableTypes.Resolve(constrained.Value) is not null)
            {
                // A nullable answers as its box does: with its underlying type, or, empty, with a NullReferenceException.
                boxed.Add(new(index - 1, constrained.Value, []));
                constrained = null;
            }
            if (constrained is not null)
            {
                instructions[index - 1] = instructions[index - 1] with
                {
                    Operation = CilOperation.Nop,
                    Operand = new CilOperand.None(),
                };
            }
            instructions[index] = call with
            {
                Operation = replacement.Value,
                Operand = replacement switch
                {
                    CilOperation.GetObjectType when constrained is not null => constrained,
                    CilOperation.MaterializeMethod or CilOperation.MaterializeField =>
                        new CilOperand.Index(target.Signature.ParameterTypes.Length),
                    _ => new CilOperand.None(),
                },
            };
            changed = true;
        }
        if (!changed) return body;
        var rewritten = body with { Instructions = [.. instructions] };
        return boxed.Count == 0 ? rewritten : _boxer.Box(rewritten, boxed);
    }

    private static bool IsTypeFactsLookup(MethodInstanceModel method) =>
        method.Definition.IsStatic &&
        method.Signature.ReturnSignatureType.StackKind == CliValueKind.NativeInt &&
        method.Signature.ParameterSignatureTypes.IsEmpty;
}
