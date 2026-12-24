// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

// A type as a person reads it in an NW1019 report: its full name, or its canonical name where it has none.
internal static class AttributeQueryTypeName
{
    internal static string Of(CliTypeIdentity type) => type.FullName ?? type.CanonicalName;
}
