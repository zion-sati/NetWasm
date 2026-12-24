// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal sealed class MethodArgumentBinder(IMethodInstanceResolver methodInstances, ISymbolFormatter symbols) : IMethodArgumentBinder
{
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel Bind(MethodInstanceModel method, ImmutableArray<CliTypeIdentity> methodArguments) =>
        _methodInstances.ResolveMethodInstance(
            method.Definition.Key.Assembly,
            method.Definition.Key.MetadataToken,
            _symbols.Format(method.Definition),
            0,
            new CliGenericContext(
                method.DeclaringType.Shape == CliTypeShape.GenericInstantiation ? method.DeclaringType.TypeArguments : [],
                methodArguments));
}
