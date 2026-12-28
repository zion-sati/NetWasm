// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Delegates;

internal sealed class DelegateInvokeResolver(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IDelegateInvokeResolver
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel? Resolve(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) || type.ContainsGenericParameters)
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
            invoke.Key.Assembly, invoke.Key.MetadataToken, _symbols.Format(invoke), 0,
            new CliGenericContext(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [], []));
    }
}
