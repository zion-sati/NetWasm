// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class GeneratedRegexMethodNamerTests
{
    private readonly GeneratedRegexMethodNamer _names = new();

    [Fact]
    public void EveryPartOfADeclarationAndMemberIsInTheName()
    {
        var declaration = new RegexDeclaration("a", RegexOptions.None, HasTimeout: false);
        var member = new RegexMember("IsMatch", ["string", "string"], "bool");
        string[] names =
        [
            _names.Name(declaration),
            _names.Name(declaration with { Pattern = "b" }),
            _names.Name(declaration with { Options = RegexOptions.IgnoreCase }),
            _names.Name(declaration with { HasTimeout = true }),
            _names.Name(member, declaration),
            _names.Name(member, declaration with { Pattern = "b" }),
            _names.Name(member with { Name = "Count" }, declaration),
            _names.Name(member with { Parameters = ["global::System.ReadOnlySpan<char>", "string"] }, declaration),
            _names.Name(new RegexMember(RegexMember.Constructor, ["string"], "void"), declaration),
        ];

        Assert.Equal(names.Length, names.Distinct().Count());
        Assert.All(names, name => Assert.Matches("^[A-Za-z]+_[0-9a-f]{32}$", name));
        Assert.StartsWith("New_", names[^1], StringComparison.Ordinal);
        Assert.Equal(names[4], new GeneratedRegexMethodNamer().Name(member, declaration));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var declaration = new RegexDeclaration("a", RegexOptions.None, HasTimeout: false);

        Assert.Throws<ArgumentNullException>(() => _names.Name(null!));
        Assert.Throws<ArgumentNullException>(() => _names.Name(null!, declaration));
        Assert.Throws<ArgumentNullException>(() => _names.Name(new RegexMember("IsMatch", ["string", "string"], "bool"), null!));
    }
}
