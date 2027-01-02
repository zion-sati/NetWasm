// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class StringCreationMethodResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : IStringCreationMethodResolver
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ConcurrentDictionary<EntityKey, MethodInstanceModel> _targets = new();

    public MethodInstanceModel Resolve(MethodDefinitionModel constructor, int offset)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        return _targets.GetOrAdd(constructor.Key, _ =>
        {
            var parameters = constructor.Signature.ParameterSignatureTypes;
            var method = _types.FindType("System.String", "a string constructor").Methods.Select(_methods.GetMethod)
                .SingleOrDefault(method => method is { Name: "Ctor", IsStatic: true } &&
                    method.Signature.ParameterSignatureTypes.SequenceEqual(parameters)) ??
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.UnsupportedMetadata,
                    "the System.String constructor signature is not supported",
                    "System.String",
                    offset));
            return _instances.ResolveMethodInstance(
                method.Key.Assembly, method.Key.MetadataToken, _symbols.Format(method), 0);
        });
    }
}
