// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

// (MethodInfo)MethodBase.GetMethodFromHandle(ldtoken TDelegate.Invoke), which C# writes for f.Invoke(x) in an expression
// tree, calls InvokedDelegates.Method<TDelegate>, whose description of Invoke the interpreter runs.
internal sealed class DelegateInvokeTokenRewriter(
    ITreeMethodReader treeMethods,
    IDelegateMethodClassifier delegateMethods,
    ITypedTreeMethodResolver typedMethods,
    ITreeMethodTokenWriter tokens) : IMethodRewriteRule
{
    private readonly ITreeMethodReader _treeMethods = treeMethods ?? throw new ArgumentNullException(nameof(treeMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly ITypedTreeMethodResolver _typedMethods = typedMethods ?? throw new ArgumentNullException(nameof(typedMethods));
    private readonly ITreeMethodTokenWriter _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        var changed = false;
        for (var cast = 0; cast < instructions.Count; cast++)
        {
            if (body.Instructions[cast].Operation != CilOperation.CastClass ||
                _treeMethods.Read(body.Instructions, cast + 1) is not { DeclaringType: { ContainsGenericParameters: false } delegateType } method ||
                _delegateMethods.Classify(method) != DelegateMethodKind.Invoke)
            {
                continue;
            }
            _tokens.Write(instructions, cast, _typedMethods.Resolve(DelegateInvocationBodyRewriter.InvokedDelegates, "Method", delegateType));
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;
    }
}
