// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

internal static class CaughtTypes
{
    public static CliTypeIdentity Object { get; } = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);

    // Every object thrown is an Exception, so a catch of one takes them all.
    public static bool TakesEvery(CliTypeIdentity type) => type.CanonicalName == Object.CanonicalName ||
        type.FullName == "System.Object" || type.FullName == "System.Exception";
}
