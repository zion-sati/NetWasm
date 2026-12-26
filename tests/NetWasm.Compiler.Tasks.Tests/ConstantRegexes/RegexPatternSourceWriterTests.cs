// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class RegexPatternSourceWriterTests
{
    private readonly RegexPatternSourceWriter _writer = new(new GeneratedRegexNames(), new AsciiLiteralWriter());

    [Fact]
    public void DeclaresThePatternWithItsOptions() => Assert.Equal(
        "        [GeneratedRegex(\"a\", (RegexOptions)513)]\n        internal static partial Regex P_a_False();\n",
        _writer.Write(new("a", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, HasTimeout: false)));

    [Fact]
    public void ATimeoutIsTheCallers()
    {
        var source = _writer.Write(new("a", RegexOptions.CultureInvariant, HasTimeout: true));

        Assert.Contains("[GeneratedRegex(\"a\", (RegexOptions)512, 1)]", source, StringComparison.Ordinal);
        Assert.Contains("s_P_a_True is { } last && last.MatchTimeout == matchTimeout ? last", source, StringComparison.Ordinal);
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new RegexPatternSourceWriter(null!, new AsciiLiteralWriter()));
        Assert.Throws<ArgumentNullException>(() => new RegexPatternSourceWriter(new GeneratedRegexNames(), null!));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!));
    }
}
