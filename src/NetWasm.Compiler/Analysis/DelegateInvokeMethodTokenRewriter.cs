// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// DelegateMetadata.InvokeMethodHandle<TDelegate>() becomes the method token of TDelegate's Invoke,
// so a delegate type carries Invoke metadata only where code names it when compiling. A type
// argument that is not a delegate type calls ThrowNotDelegate instead.
internal sealed class DelegateInvokeMethodTokenRewriter(
    ICalledMethodResolver calledMethods,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    internal const string MetadataType = "System.Runtime.CompilerServices.DelegateMetadata";

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions.ToBuilder();
        DelegateInvokeMethods? invokeMethods = null;
        var changed = false;
        for (var index = 0; index < instructions.Count; index++)
        {
            var call = instructions[index];
            if (call.Operation != CilOperation.Call ||
                calledMethods.Resolve(call) is not { MethodArguments: [var delegateType] } target ||
                target.Definition.Name != "InvokeMethodHandle" ||
                symbols.Format(target.Definition.DeclaringType) != MetadataType)
            {
                continue;
            }
            invokeMethods ??= new(typeDefinitions, methods, methodInstances, symbols);
            instructions[index] = invokeMethods.Resolve(delegateType) is { } invoke
                ? call with { Operation = CilOperation.LoadMethodToken, Operand = new CilOperand.MethodInstance(invoke) }
                : call with { Operand = new CilOperand.MethodInstance(Thrower(target)) };
            changed = true;
        }
        return changed ? body with { Instructions = instructions.ToImmutable() } : body;
    }

    private MethodInstanceModel Thrower(MethodInstanceModel handle)
    {
        var handleType = typeDefinitions.ResolveTypeIdentity(handle.DeclaringType);
        var thrower = handleType.Methods
            .Select(methods.GetMethod)
            .ContractMember(method => method.Name == "ThrowNotDelegate", handleType.FullName, "ThrowNotDelegate");
        return methodInstances.ResolveMethodInstance(
            thrower.Key.Assembly, thrower.Key.MetadataToken, symbols.Format(thrower), 0);
    }
}
