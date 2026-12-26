// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class RegexReplacementSourceWriterTests
{
    private static readonly RegexDeclaration Plain = new("a", RegexOptions.CultureInvariant, HasTimeout: false);
    private static readonly RegexDeclaration Timed = Plain with { HasTimeout = true };

    private readonly RegexReplacementSourceWriter _writer = new(new GeneratedRegexNames());

    [Fact]
    public void AConstructorsReplacementMakesAnObjectOfItsOwn()
    {
        Assert.Equal(
            "        public static Regex _ctor1_a(string a0) =>\n            Instances.Create(Patterns.P_a_False(), a0, RegexOptions.None);\n",
            _writer.Write(new(".ctor", ["string"], "void"), Plain));
        Assert.EndsWith("            Instances.Create(Patterns.P_a_True(), a0, a1, a2);\n",
            _writer.Write(new(".ctor", ["string", RegexMember.Options, RegexMember.Timeout], "void"), Timed), StringComparison.Ordinal);
    }

    [Fact]
    public void AStaticMethodsReplacementUsesTheSharedObject()
    {
        Assert.Equal(
            "        public static string Replace3_a(string a0, string a1, string a2) =>\n            Patterns.P_a_False().Replace(a0, a2);\n",
            _writer.Write(new("Replace", ["string", "string", "string"], "string"), Plain));
        Assert.EndsWith("            Patterns.P_a_True(a1, a2, a3).Count(a0);\n",
            _writer.Write(new("Count", ["global::System.ReadOnlySpan<char>", "string", RegexMember.Options, RegexMember.Timeout], "int"), Timed),
            StringComparison.Ordinal);
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new RegexReplacementSourceWriter(null!));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, Plain));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(new(".ctor", ["string"], "void"), null!));
    }
}
