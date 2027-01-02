// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal sealed class TypedFormatResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : ITypedFormatResolver
{
    private const string HelperType = "System.Text.TypedCompositeFormat";

    private readonly ConcurrentDictionary<CompositeFormatCall, MethodDefinitionModel> _helpers = new();
    private readonly ITypeFinder _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances =
        instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ISymbolFormatter _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));

    // TypedCompositeFormat.Format for the argument count, with a provider first or none, with each argument's type
    // and then each hole type.
    public MethodInstanceModel Resolve(CompositeFormatCall call, ImmutableArray<CliTypeIdentity> typeArguments)
    {
        // AppendFormat's helper takes the builder first.
        var name = call.Builder ? "AppendFormat" : "Format";
        var first = call.Builder ? 1 : 0;
        var helper = _helpers.GetOrAdd(call, call => _types.FindType(HelperType, "a formatted string").Methods
            .Select(_methods.GetMethod)
            .ContractMember(method => method.Name == name && method.GenericArity == 2 * call.Arguments &&
                (method.Signature.ParameterSignatureTypes[first].FullName == "System.IFormatProvider") == call.Provider, HelperType,
                name, $"of {2 * call.Arguments} type parameter(s){(call.Provider ? " taking a provider" : "")}"));
        return _instances.ResolveMethodInstance(
            helper.Key.Assembly,
            helper.Key.MetadataToken,
            _symbols.Format(helper),
            0,
            new CliGenericContext([], typeArguments));
    }
}
