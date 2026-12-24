// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// typeof(T).GetEnumUnderlyingType() and Enum.GetUnderlyingType(typeof(T)), for an enum T with no generic parameters in
// its identity, become typeof of T's underlying type: the type token is the underlying type's and the call goes. A
// comparison of the result with typeof(int) or another type then folds (ClosedTypeComparisonRewriter), so a method
// closed over T keeps only the arm its underlying type takes. A T that is no enum keeps the call, which throws as
// .NET's does.
internal sealed class ClosedEnumUnderlyingTypeRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    ITypeDefinitionResolver types,
    IBranchTargetFinder branchTargets) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITypeDefinitionResolver _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[]? instructions = null;
        var targets = _branchTargets.Find(body.Instructions);
        for (var index = 2; index < body.Instructions.Length; index++)
        {
            var token = body.Instructions[index - 2];
            var materialization = body.Instructions[index - 1];
            var call = body.Instructions[index];
            if (token is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var type } } ||
                type.ContainsGenericParameters || type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
                materialization.Operation != CilOperation.MaterializeType ||
                call.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                targets.Contains(materialization.Offset) || targets.Contains(call.Offset) ||
                !ReadsUnderlyingType(call) ||
                _types.ResolveTypeIdentity(type) is not { IsEnum: true, EnumUnderlyingType: var underlying })
            {
                continue;
            }
            instructions ??= [.. body.Instructions];
            instructions[index - 2] = token with { Operand = new CilOperand.TypeIdentity(underlying) };
            instructions[index] = call with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        return instructions is null ? body : body with { Instructions = [.. instructions] };
    }

    // Type.GetEnumUnderlyingType() on the type, or Enum.GetUnderlyingType given it.
    private bool ReadsUnderlyingType(CilInstruction call) =>
        _calledMethods.Resolve(call) is { Definition: var definition, Signature.ParameterSignatureTypes: var parameters } &&
        (definition.IsStatic, definition.Name, parameters.Length, _symbols.Format(definition.DeclaringType)) is
            (false, "GetEnumUnderlyingType", 0, "System.Type") or (true, "GetUnderlyingType", 1, "System.Enum");
}
