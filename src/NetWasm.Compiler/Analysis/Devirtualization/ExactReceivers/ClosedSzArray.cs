// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// A type as an SZ array of known elements, or null.
internal static class ClosedSzArray
{
    public static CliTypeIdentity? Of(CliTypeIdentity? type) =>
        type is { Shape: CliTypeShape.SzArray, ContainsGenericParameters: false } ? type : null;
}
