// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

internal static class ExpressionAssert
{
    /// <summary>Compares an expression's code and its helpers, each written as its file and name.</summary>
    public static void Equal(string code, string[] helpers, HostExpression? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(code, actual.Code);
        Assert.Equal(helpers, actual.Helpers.Select(helper => $"{helper.Module}#{helper.Name}"));
    }
}
