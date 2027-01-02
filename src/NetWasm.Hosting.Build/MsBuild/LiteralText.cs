// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>For the name and the data of an MSBuild item, which would take the text %41 for the letter A.</summary>
internal static class LiteralText
{
    public static string Of(string text) => text.Replace("%", "%25", StringComparison.Ordinal);
}
