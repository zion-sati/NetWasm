// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// A class without a ToString() of its own runs Object's, which prints the type's name.
internal sealed class PrintedReceiverTypeReader(ISymbolFormatter symbols) : IPrintedReceiverTypeReader
{
    // Each type costs its name and a test, some 60 to 100 bytes, against the 18 KB or more of the type names' loader.
    internal const int MaximumTypes = 8;

    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public ImmutableArray<CliTypeIdentity> Read(DispatchCallSiteModel site)
    {
        ArgumentNullException.ThrowIfNull(site);
        return site is { PreciseTargets: true, Declaration.Definition.Name: "ToString", Targets.Length: > 0 and <= MaximumTypes } &&
            site.Targets.All(target => !target.ReceiverType.IsValueType && PrintsItsType(target.Method))
                ? [.. site.Targets.Select(static target => target.ReceiverType)]
                : [];
    }

    private bool PrintsItsType(MethodInstanceModel method) =>
        method.Definition is { Name: "ToString", IsStatic: false } && method.Signature.ParameterSignatureTypes.IsEmpty &&
        _symbols.Format(method.Definition.DeclaringType) == "System.Object";
}
