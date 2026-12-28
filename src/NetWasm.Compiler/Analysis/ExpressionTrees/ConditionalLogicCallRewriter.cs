// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// C# builds `a && b` of a type with its own true and false operators, in an expression tree, as Expression.AndAlso(a, b, &),
// which finds the two operators by reflection, and `a || b` as OrElse(a, b, |). With the operator's declaring type known
// here, the call becomes ConditionalLogicOperators' of the same name for that type, which has them. A type without both
// keeps the call, whose factory throws.
internal sealed class ConditionalLogicCallRewriter(
    ICalledMethodResolver calledMethods,
    ITreeMethodReader treeMethods,
    IBooleanOperatorResolver operators,
    ITypedTreeMethodResolver typedMethods,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    internal const string OperatorsType = "System.Linq.Expressions.ConditionalLogicOperators";

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITreeMethodReader _treeMethods = treeMethods ?? throw new ArgumentNullException(nameof(treeMethods));
    private readonly IBooleanOperatorResolver _operators = operators ?? throw new ArgumentNullException(nameof(operators));
    private readonly ITypedTreeMethodResolver _typedMethods = typedMethods ?? throw new ArgumentNullException(nameof(typedMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        var changed = false;
        for (var index = 0; index < instructions.Count; index++)
        {
            if (FactoryName(instructions[index]) is not { } factory ||
                _treeMethods.Read(body.Instructions, index) is not { DeclaringType: { ContainsGenericParameters: false } declaringType } ||
                _operators.Resolve(declaringType, isTrue: true) is null || _operators.Resolve(declaringType, isTrue: false) is null)
            {
                continue;
            }
            instructions[index] = instructions[index] with
            {
                Operand = new CilOperand.MethodInstance(_typedMethods.Resolve(OperatorsType, factory, declaringType)),
            };
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;
    }

    private string? FactoryName(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is { Definition: { Name: "AndAlso" or "OrElse" } method } &&
        method.Signature.ParameterTypes.Length == 3 &&
        _symbols.Format(method.DeclaringType) == "System.Linq.Expressions.Expression"
            ? method.Name
            : null;
}
