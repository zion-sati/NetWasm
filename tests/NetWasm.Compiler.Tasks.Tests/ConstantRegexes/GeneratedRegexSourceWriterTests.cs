// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class GeneratedRegexSourceWriterTests
{
    private static readonly CallReplacementMethod Caller = new("Program", Guid.Empty, 0x06000001);
    private static readonly RegexMember Constructor = new(".ctor", ["string"], "void");
    private static readonly RegexMember Replace = new("Replace", ["string", "string", "string"], "string");

    private readonly GeneratedRegexSourceWriter _writer = new(new GeneratedRegexNames(), new Patterns(), new Replacements());

    [Fact]
    public void EachDeclarationAndReplacementIsWrittenOnceInAnOrderOfItsOwn()
    {
        var calls = new[] { Call(Constructor, "b"), Call(Replace, "a"), Call(Constructor, "a"), Call(Constructor, "b") };
        var source = _writer.Write(calls);

        Assert.Contains("class Patterns\n    {\ndeclares a\n\ndeclares b\n    }\n", source, StringComparison.Ordinal);
        Assert.EndsWith("public static class Calls\n    {\nReplace of a\n\n.ctor of a\n\n.ctor of b\n    }\n}\n", source, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", source, StringComparison.Ordinal);
        Assert.Equal(source, _writer.Write(calls.Reverse()));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var names = new GeneratedRegexNames();

        Assert.Throws<ArgumentNullException>(() => new GeneratedRegexSourceWriter(null!, new Patterns(), new Replacements()));
        Assert.Throws<ArgumentNullException>(() => new GeneratedRegexSourceWriter(names, null!, new Replacements()));
        Assert.Throws<ArgumentNullException>(() => new GeneratedRegexSourceWriter(names, new Patterns(), null!));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!));
    }

    private static ConstantRegexCall Call(RegexMember member, string pattern) =>
        new(Caller, 0, member, new(pattern, RegexOptions.CultureInvariant, HasTimeout: false));

    private sealed class Patterns : IRegexPatternSourceWriter
    {
        public string Write(RegexDeclaration declaration) => $"declares {declaration.Pattern}\n";
    }

    private sealed class Replacements : IRegexReplacementSourceWriter
    {
        public string Write(RegexMember member, RegexDeclaration declaration) => $"{member.Name} of {declaration.Pattern}\n";
    }
}
