// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

internal static class HostArgumentName
{
    /// <summary>The name of an import's parameter in its line. A nullable has a second one, made from it.</summary>
    public static string Of(int parameter) => $"a{parameter}";
}
