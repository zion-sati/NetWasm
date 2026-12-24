// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// typeof(T).IsValueType, IsEnum, IsPrimitive, IsGenericType and IsByRefLike, for a T with no generic parameters in its
// identity, fold to what .NET reports, as the JIT folds these intrinsics: a method closed over T keeps only the branch
// its T takes (upstream's "if (typeof(T).IsEnum)" in a generic formatter, for example, reaches nothing of enums for
// T = object). A generic type's definition named by its token (typeof(Box<>)) has no parameters in its identity, and
// is answered as .NET answers for it.
internal sealed class ClosedTypePropertyCallRewriter(
    ITypePropertyCallReader properties,
    IClosedTypePropertyAnswerer answers,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly ITypePropertyCallReader _properties = properties ??
        throw new ArgumentNullException(nameof(properties));
    private readonly IClosedTypePropertyAnswerer _answers = answers ??
        throw new ArgumentNullException(nameof(answers));
    private readonly INonFallthroughEntryFinder _entries = entries ??
        throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var instructions = body.Instructions.ToArray();
        var entryOffsets = _entries.Find(body);
        var changed = false;
        for (var index = 2; index < instructions.Length; index++)
        {
            var token = instructions[index - 2];
            var materialization = instructions[index - 1];
            var call = instructions[index];
            if (token.Operation != CilOperation.LoadTypeToken ||
                token.Operand is not CilOperand.TypeIdentity { Value: var type } ||
                type.ContainsGenericParameters ||
                materialization.Operation != CilOperation.MaterializeType ||
                call.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                token.NextOffset != materialization.Offset ||
                materialization.NextOffset != call.Offset ||
                entryOffsets.Contains(materialization.Offset) ||
                entryOffsets.Contains(call.Offset) ||
                _properties.Read(call) is not { } property)
            {
                continue;
            }

            instructions[index - 2] = token with
            {
                Operation = CilOperation.Nop,
                Operand = new CilOperand.None(),
            };
            instructions[index - 1] = materialization with
            {
                Operation = CilOperation.Nop,
                Operand = new CilOperand.None(),
            };
            instructions[index] = call with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(_answers.Answer(property, type) ? 1 : 0),
            };
            changed = true;
        }

        return changed ? body with { Instructions = [.. instructions] } : body;
    }
}
