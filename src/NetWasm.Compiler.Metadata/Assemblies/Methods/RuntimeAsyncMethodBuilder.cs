// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

internal sealed class RuntimeAsyncMethodBuilder : IRuntimeAsyncMethodBuilder
{
    public ImmutableArray<MethodDefinitionModel> Build(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!method.IsRuntimeAsync) return [];
        var methods = ImmutableArray.CreateBuilder<MethodDefinitionModel>(2);
        if (method.RuntimeAsyncBody is { } body)
        {
            methods.Add(new MethodDefinitionModel(body, method.DeclaringType, method.Name, method.IsStatic,
                RuntimeAsyncBodies.Signature(method.Signature), RelativeVirtualAddress: 0)
            {
                RuntimeAsyncBodyOf = method.Key,
                GenericArity = method.GenericArity,
                IsAggressiveInlining = method.IsAggressiveInlining,
                IsNoInlining = method.IsNoInlining,
                IsSynchronized = method.IsSynchronized,
                IsStackTraceHidden = method.IsStackTraceHidden,
            });
        }
        if (RuntimeAsyncResumers.Needs(method.Signature))
        {
            methods.Add(new MethodDefinitionModel(
                new EntityKey(method.Key.Assembly, RuntimeAsyncResumers.Token(method.Key.MetadataToken)), method.DeclaringType,
                $"<resume>{method.Name}", method.IsStatic, new MethodSignatureModel(method.Signature.ReturnSignatureType, []),
                RelativeVirtualAddress: 0)
            {
                RuntimeAsyncResumer = method.Key,
                GenericArity = method.GenericArity,
                IsStackTraceHidden = true,
            });
        }
        return methods.ToImmutable();
    }
}
