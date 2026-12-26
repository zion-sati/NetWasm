// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

// CoreLib's two span types and their length field, by name: pure functions of a type's identity. The assembly is part of
// the name, so a program's own type named System.Span is not one.
internal static class SpanTypes
{
    internal const string LengthField = "_length";

    internal static bool IsSpan(CliTypeIdentity type) =>
        type is
        {
            Shape: CliTypeShape.GenericInstantiation,
            ElementType.CanonicalName: "[NetWasm.CoreLib]System.ReadOnlySpan`1" or "[NetWasm.CoreLib]System.Span`1",
        };
}
