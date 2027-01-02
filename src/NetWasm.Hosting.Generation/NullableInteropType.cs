// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>The name of a nullable interop type: its scalar's and a question mark.</summary>
internal static class NullableInteropType
{
    public static string? Underlying(string type) => type.EndsWith('?') ? type[..^1] : null;
}
