// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

/// <summary>Finds the marker a type takes, where the one given does not fit it.</summary>
public interface IJavaScriptMarkerMismatchFinder
{
    /// <summary>
    /// Null when the marker fits the type; otherwise the marker the type takes.
    /// <paramref name="invoke"/> gives a delegate's Invoke signature, null for any other type.
    /// </summary>
    string? Find(CliTypeIdentity type, string marker, Func<CliTypeIdentity, MethodSignatureModel?> invoke);
}
