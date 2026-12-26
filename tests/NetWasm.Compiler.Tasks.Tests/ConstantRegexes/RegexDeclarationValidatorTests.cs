// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class RegexDeclarationValidatorTests
{
    private readonly RegexDeclarationValidator _validator = new();

    [Theory]
    [InlineData("a+", RegexOptions.None, true)]
    [InlineData("a+", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.ExplicitCapture | RegexOptions.Singleline |
        RegexOptions.IgnorePatternWhitespace | RegexOptions.RightToLeft, true)]
    [InlineData("a+", RegexOptions.ECMAScript, true)]
    [InlineData("\ud83d\ude00", RegexOptions.None, true)]
    [InlineData("(", RegexOptions.None, false)]
    [InlineData("a+", RegexOptions.ECMAScript | RegexOptions.RightToLeft, false)]
    [InlineData("a+", RegexOptions.NonBacktracking, false)]
    [InlineData("a+", (RegexOptions)0x0800, false)]
    [InlineData("a+", (RegexOptions)(-1), false)]
    public void OnlyWhatTheGeneratorAcceptsIsDeclared(string pattern, RegexOptions options, bool expected) =>
        Assert.Equal(expected, _validator.Accepts(new(pattern, options | RegexOptions.CultureInvariant, HasTimeout: false)));

    [Fact]
    public void ALoneSurrogateIsNotDeclared()
    {
        Assert.False(_validator.Accepts(new("a" + (char)0xd83d, RegexOptions.None, HasTimeout: false)));
        Assert.False(_validator.Accepts(new((char)0xd83d + "a", RegexOptions.None, HasTimeout: false)));
        Assert.Throws<ArgumentNullException>(() => _validator.Accepts(null!));
    }
}
