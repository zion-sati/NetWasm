// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal sealed class BooleanOperatorResolver(
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IBooleanOperatorResolver
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel? Resolve(CliTypeIdentity type, bool isTrue)
    {
        ArgumentNullException.ThrowIfNull(type);
        var context = new CliGenericContext(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [], []);
        // A struct may also declare one on its nullable.
        return _typeDefinitions.ResolveTypeIdentity(type).Methods
            .Select(_methods.GetMethod)
            .Where(method => method.IsStatic && method.Name == (isTrue ? "op_True" : "op_False"))
            .Select(method => _methodInstances.ResolveMethodInstance(
                method.Key.Assembly, method.Key.MetadataToken, _symbols.Format(method), 0, context))
            .SingleOrDefault(method => method.Signature.ParameterSignatureTypes is [var parameter] && parameter.Equals(type));
    }
}
