// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

internal sealed class BoundaryConversionCollector(IJavaScriptConversionResolver conversions) : IBoundaryConversionCollector
{
    private readonly IJavaScriptConversionResolver _conversions =
        conversions ?? throw new ArgumentNullException(nameof(conversions));

    // CoreLib's conversions stay out of a program whose boundaries pass nothing to convert.
    public ImmutableDictionary<string, MethodInstanceModel> Collect(
        IEnumerable<BoundaryValue> values,
        ImmutableArray<MethodInstanceModel>.Builder enqueuedMethods)
    {
        var resolved = ImmutableDictionary.CreateBuilder<string, MethodInstanceModel>(StringComparer.Ordinal);
        foreach (var name in values.Select(Name).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            var conversion = _conversions.Resolve(name);
            resolved.Add(name, conversion);
            enqueuedMethods.Add(conversion);
        }
        return resolved.ToImmutable();
    }

    private static string? Name(BoundaryValue value)
    {
        var type = JavaScriptNullable.Unwrap(value.Type);
        return value.EntersManaged ? JavaScriptConversion.ToManaged(type) : JavaScriptConversion.FromManaged(type);
    }
}
