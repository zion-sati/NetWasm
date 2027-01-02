// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// C# writes a method group in an expression tree as a call of MethodInfo.CreateDelegate(Type, object), whose first
// argument is a constant of typeof(TDelegate). The token of CreateDelegate then calls MethodGroups.CreateDelegate<TDelegate>,
// whose method makes such delegates. A call with any other type stays, and compiling its tree throws.
internal sealed class MethodGroupTokenRewriter(
    ITreeMethodReader treeMethods,
    IDelegateInvokeResolver invokes,
    ITypedTreeMethodResolver typedMethods,
    ITreeMethodTokenWriter tokens,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private const string HelperType = "System.Linq.Expressions.MethodGroups";

    private readonly ITreeMethodReader _treeMethods = treeMethods ?? throw new ArgumentNullException(nameof(treeMethods));
    private readonly IDelegateInvokeResolver _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ITypedTreeMethodResolver _typedMethods = typedMethods ?? throw new ArgumentNullException(nameof(typedMethods));
    private readonly ITreeMethodTokenWriter _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        var changed = false;
        for (var cast = 0; cast < instructions.Count; cast++)
        {
            if (body.Instructions[cast].Operation != CilOperation.CastClass ||
                FirstArgumentType(body.Instructions, cast + 1) is not { } delegateType ||
                _treeMethods.Read(body.Instructions, cast + 1) is not { } method || !IsCreateDelegate(method) ||
                _invokes.Resolve(delegateType) is null)
            {
                continue;
            }
            _tokens.Write(instructions, cast, _typedMethods.Resolve(HelperType, "CreateDelegate", delegateType));
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;
    }

    // new Expression[2] { typeof(T) ... }: the type whose token is the array's first element.
    private static CliTypeIdentity? FirstArgumentType(ImmutableArray<CilInstruction> instructions, int array) =>
        array + 4 < instructions.Length &&
        instructions[array] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 2 } } &&
        instructions[array + 1].Operation == CilOperation.NewArray && instructions[array + 2].Operation == CilOperation.Duplicate &&
        instructions[array + 3] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } } &&
        instructions[array + 4] is { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: { ContainsGenericParameters: false } type } }
            ? type
            : null;

    private bool IsCreateDelegate(MethodInstanceModel method) =>
        method.Definition.Name == "CreateDelegate" && method.Signature.ParameterSignatureTypes.Length == 2 &&
        _symbols.Format(method.Definition.DeclaringType) == "System.Reflection.MethodInfo";
}
