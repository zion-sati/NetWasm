// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class AsciiLiteralWriterTests
{
    private readonly AsciiLiteralWriter _literals = new();

    [Fact]
    public void WhatIsNotPrintableAsciiIsEscaped()
    {
        Assert.Equal(""" "a\u0022\u005c\u000a\u00e9\u2028~" """.Trim(), _literals.Write("a\"\\\n\u00e9\u2028~"));
        Assert.Equal("\"\"", _literals.Write(""));
        Assert.Throws<ArgumentNullException>(() => _literals.Write(null!));
    }
}
