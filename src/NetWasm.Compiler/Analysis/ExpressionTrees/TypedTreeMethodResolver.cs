// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal sealed class TypedTreeMethodResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : ITypedTreeMethodResolver
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel Resolve(string typeName, string methodName, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        ArgumentNullException.ThrowIfNull(methodName);
        ArgumentNullException.ThrowIfNull(type);
        var helper = _types.FindType(typeName, "expression trees")
            .Methods.Select(_methods.GetMethod).ContractMember(method => method.Name == methodName, typeName, methodName);
        return _methodInstances.ResolveMethodInstance(
            helper.Key.Assembly, helper.Key.MetadataToken, _symbols.Format(helper), 0, new CliGenericContext([], [type]));
    }
}
