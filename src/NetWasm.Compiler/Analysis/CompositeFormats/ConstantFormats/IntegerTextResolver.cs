// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class IntegerTextResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : IIntegerTextResolver
{
    private const string StringHelperType = "System.Text.StringCompositeFormat";

    private readonly ConcurrentDictionary<string, MethodInstanceModel> _texts = new(StringComparer.Ordinal);
    private readonly ITypeFinder _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances =
        instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ISymbolFormatter _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));

    // StringCompositeFormat.Text for a primitive integer.
    public MethodInstanceModel Resolve(CliTypeIdentity integer) =>
        _texts.GetOrAdd(integer.CanonicalName, _ =>
        {
            var text = _types.FindType(StringHelperType, "an integer in a formatted string").Methods
                .Select(_methods.GetMethod)
                .ContractMember(method => method.Name == "Text" &&
                    method.Signature.ParameterSignatureTypes[0].CanonicalName == integer.CanonicalName, StringHelperType, "Text",
                    $"taking {integer.CanonicalName}");
            return _instances.ResolveMethodInstance(
                text.Key.Assembly, text.Key.MetadataToken, _symbols.Format(text), 0, new CliGenericContext([], []));
        });
}
