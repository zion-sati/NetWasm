// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class StringFormatResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : IStringFormatResolver
{
    private const string StringHelperType = "System.Text.StringCompositeFormat";

    private readonly ConcurrentDictionary<int, MethodDefinitionModel> _stringHelpers = new();
    private readonly ITypeFinder _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances =
        instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ISymbolFormatter _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));

    // StringCompositeFormat.Format for the arguments' types.
    public MethodInstanceModel Resolve(CliTypeIdentity[] typeArguments)
    {
        var helper = _stringHelpers.GetOrAdd(typeArguments.Length, count => _types.FindType(StringHelperType, "a formatted string").Methods
            .Select(_methods.GetMethod)
            .ContractMember(method => method.Name == "Format" && method.GenericArity == count, StringHelperType, "Format",
                $"of {count} type parameter(s)"));
        return _instances.ResolveMethodInstance(
            helper.Key.Assembly, helper.Key.MetadataToken, _symbols.Format(helper), 0, new CliGenericContext([], [.. typeArguments]));
    }
}
