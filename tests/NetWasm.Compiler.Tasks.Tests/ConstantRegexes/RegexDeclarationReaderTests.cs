// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using System.Text.RegularExpressions;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class RegexDeclarationReaderTests
{
    private static readonly RegexMember Constructor = new(".ctor", ["string"], "void");
    private static readonly RegexMember WithOptions = new(".ctor", ["string", RegexMember.Options], "void");
    private static readonly RegexMember IsMatch =
        new("IsMatch", ["string", "string", RegexMember.Options, RegexMember.Timeout], "bool");

    private readonly RegexDeclarationReader _reader = new();

    [Fact]
    public void CallsThatMatchAlikeShareADeclaration()
    {
        var declaration = new RegexDeclaration("a", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, HasTimeout: false);

        foreach (var options in new[] { RegexOptions.IgnoreCase, RegexOptions.IgnoreCase | RegexOptions.Compiled, declaration.Options })
            Assert.Equal(declaration, _reader.Read(WithOptions, Call(OpCodes.Newobj, "a", (int)options)));
        Assert.Equal(declaration with { Options = RegexOptions.CultureInvariant }, _reader.Read(Constructor, Call(OpCodes.Newobj, "a")));
        Assert.Equal(declaration with { HasTimeout = true },
            _reader.Read(IsMatch, Call(OpCodes.Call, null, "a", (int)RegexOptions.IgnoreCase, null)));
    }

    [Fact]
    public void ACallThatMakesNoRegexOfConstantsHasNone()
    {
        Assert.Null(_reader.Read(Constructor, Call(OpCodes.Newobj, [null])));
        Assert.Null(_reader.Read(WithOptions, Call(OpCodes.Newobj, "a", null)));
        // A derived class's constructor, calling its base's.
        Assert.Null(_reader.Read(Constructor, Call(OpCodes.Call, "a")));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, Call(OpCodes.Newobj, "a")));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Constructor, null!));
    }

    private static ConstantCall Call(OpCode operation, params object?[] arguments) => new(0, operation, 0x0a000001, [.. arguments]);
}
