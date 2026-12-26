// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeNames;

internal sealed class KnownTypeTextResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : IKnownTypeTextResolver
{
    private const string TextType = "System.Text.KnownTypeText";

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel Resolve(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var choose = _types.FindType(TextType, "a known type's name").Methods.Select(_methods.GetMethod)
            .ContractMember(static method => method.Name == "Choose", TextType, "Choose");
        return _instances.ResolveMethodInstance(
            choose.Key.Assembly, choose.Key.MetadataToken, _symbols.Format(choose), 0, new CliGenericContext([], [type]));
    }
}
