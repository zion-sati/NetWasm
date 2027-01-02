// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ISpanLengthResolver
{
    // Span<T>.Length or ReadOnlySpan<T>.Length's getter, for the span type
    // that declares the indexer.
    MethodInstanceModel Resolve(MethodInstanceModel indexer);
}

internal sealed class SpanLengthResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : ISpanLengthResolver
{
    private readonly ConcurrentDictionary<string, MethodInstanceModel> _instances = new();

    public MethodInstanceModel Resolve(MethodInstanceModel indexer)
    {
        ArgumentNullException.ThrowIfNull(indexer);
        var span = indexer.DeclaringType;
        return _instances.GetOrAdd(span.CanonicalName, _ =>
        {
            var type = span.ElementType!.FullName!;
            var getter = types.FindType(type, "a loop over a span").Methods.Select(methods.GetMethod)
                .ContractMember(method => method is { Name: "get_Length", IsStatic: false }, type, "get_Length",
                    "as an instance method");
            return instances.ResolveMethodInstance(getter.Key.Assembly, getter.Key.MetadataToken, symbols.Format(getter), 0,
                new CliGenericContext(span.TypeArguments, []));
        });
    }
}
