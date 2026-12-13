// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// A concrete delegate type's Invoke method, instantiated for the type: what DelegateMetadata.InvokeMethodHandle<T>
// names, and what a delegate of the type runs under DynamicInvoke. Null for a type that is no concrete delegate type:
// an open one, Delegate or MulticastDelegate themselves, or one without exactly one instance Invoke.
internal sealed class DelegateInvokeMethods(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols)
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel? Resolve(CliTypeIdentity type)
    {
        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
            type.ContainsGenericParameters)
        {
            return null;
        }
        var definition = _typeDefinitions.ResolveTypeIdentity(type);
        if (definition.FullName is "System.Delegate" or "System.MulticastDelegate" ||
            definition.Methods.Select(_methods.GetMethod)
                .Where(method => method.Name == "Invoke" && !method.IsStatic).Take(2).ToArray() is not [var invoke])
        {
            return null;
        }
        return _methodInstances.ResolveMethodInstance(
            invoke.Key.Assembly,
            invoke.Key.MetadataToken,
            _symbols.Format(invoke),
            0,
            new CliGenericContext(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [], []));
    }
}
