// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddedFields;

internal sealed class AddedFieldAccessorResolver : IAddedFieldAccessorResolver
{
    private const string Holder = "System.Runtime.CompilerServices.AddedFields";

    private static readonly FrozenDictionary<CilOperation, string> Accessors = new Dictionary<CilOperation, string>
    {
        [CilOperation.LoadField] = "Load",
        [CilOperation.StoreField] = "Store",
        [CilOperation.LoadFieldAddress] = "Reference",
    }.ToFrozenDictionary();

    private readonly ITypeFinder _types;
    private readonly IMethodRepository _methods;
    private readonly IMethodInstanceResolver _instances;
    private readonly ISymbolFormatter _symbols;

    public AddedFieldAccessorResolver(ITypeFinder types, IMethodRepository methods, IMethodInstanceResolver instances, ISymbolFormatter symbols)
    {
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _instances = instances ?? throw new ArgumentNullException(nameof(instances));
        _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    }

    public MethodInstanceModel? Resolve(CilOperation operation, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!Accessors.TryGetValue(operation, out var name)) return null;
        var method = _types.FindType(Holder, "a field hot reload added to a class").Methods.Select(_methods.GetMethod)
            .ContractMember(method => method.Name == name, Holder, name, "for a field hot reload added");
        return _instances.ResolveMethodInstance(method.Key.Assembly, method.Key.MetadataToken, _symbols.Format(method), 0,
            new CliGenericContext([], [type.Unmodified()]));
    }
}
