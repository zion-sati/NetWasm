// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// Null, or the invariant culture, whose GetFormat gives no custom formatter.
internal sealed class PlainProviderClassifier(ICalledMethodResolver calledMethods) : IPlainProviderClassifier
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));

    public bool IsPlain(CilInstruction provider) => provider switch
    {
        { Operation: CilOperation.LoadNull } => true,
        { Operation: CilOperation.Call } call => _calledMethods.Resolve(call) is
        {
            Definition.Name: "get_InvariantCulture",
            DeclaringType.FullName: "System.Globalization.CultureInfo",
        },
        _ => false,
    };
}
