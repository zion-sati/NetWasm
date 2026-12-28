// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class EnumMemberValuesTests
{
    [Theory]
    [InlineData("i1", 0xF7UL, -9L)]
    [InlineData("i1", 0x7FUL, 127L)]
    [InlineData("u1", 0xF7UL, 247L)]
    [InlineData("i2", 0xFED4UL, -300L)]
    [InlineData("i2", 300UL, 300L)]
    [InlineData("u2", 0xFED4UL, 65236L)]
    [InlineData("char", 0xFED4UL, 65236L)]
    [InlineData("i4", 0xFFFFFFF7UL, 0xFFFFFFF7L)]
    [InlineData("i8", ulong.MaxValue, -1L)]
    public void ASmallSignedValueIsExtendedByItsSign(string underlying, ulong raw, long pushed) =>
        Assert.Equal(pushed, EnumMemberValues.Pushed(CliTypeIdentity.Primitive(underlying, underlying == "i8" ? CliValueKind.I8 : CliValueKind.I4), raw));

    [Fact]
    public void TheUnderlyingTypeIsNeeded() => Assert.Throws<ArgumentNullException>("underlyingType", () => EnumMemberValues.Pushed(null!, 0));
}
