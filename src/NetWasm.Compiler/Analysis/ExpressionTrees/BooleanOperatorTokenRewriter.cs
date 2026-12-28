// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// ConditionalLogicOperators.TrueOperatorHandle<TDeclaring>() becomes the token of TDeclaring's true operator, and
// FalseOperatorHandle<TDeclaring>() that of its false one. ConditionalLogicCallRewriter asks only for a type that has both.
internal sealed class BooleanOperatorTokenRewriter(
    ICalledMethodResolver calledMethods,
    IBooleanOperatorResolver operators,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IBooleanOperatorResolver _operators = operators ?? throw new ArgumentNullException(nameof(operators));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        var changed = false;
        for (var index = 0; index < instructions.Count; index++)
        {
            if (Operator(instructions[index]) is not { } @operator)
            {
                continue;
            }
            instructions[index] = instructions[index] with
            {
                Operation = CilOperation.LoadMethodToken,
                Operand = new CilOperand.MethodInstance(@operator),
            };
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;
    }

    private MethodInstanceModel? Operator(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call &&
        _calledMethods.Resolve(instruction) is
        {
            Definition: { Name: "TrueOperatorHandle" or "FalseOperatorHandle" } handle,
            MethodArguments: [{ ContainsGenericParameters: false } declaringType],
        } &&
        _symbols.Format(handle.DeclaringType) == ConditionalLogicCallRewriter.OperatorsType
            ? _operators.Resolve(declaringType, isTrue: handle.Name == "TrueOperatorHandle")
            : null;
}
