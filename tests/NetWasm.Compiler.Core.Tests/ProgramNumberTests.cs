// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using Xunit;

namespace NetWasm.Compiler.Core.Tests;

public sealed class ProgramNumberTests
{
    [Fact]
    public void ANumberIsWhatItCountsItsValueAndWhatIsAdded()
    {
        var number = new ProgramNumber(ProgramNumberKind.StringLiteral, 64);

        Assert.Equal((ProgramNumberKind.StringLiteral, 64, 0), (number.Kind, number.Value, number.Offset));
        Assert.Equal((ProgramNumberKind.StringLiteral, 64, 12), (number.Plus(12).Kind, number.Plus(12).Value, number.Plus(12).Offset));
        Assert.Equal(number.Plus(12), number.Plus(4).Plus(8));
        Assert.Equal(number.Plus(12).GetHashCode(), number.Plus(4).Plus(8).GetHashCode());
        Assert.Throws<OverflowException>(() => number.Plus(int.MaxValue).Plus(1));
        Assert.Equal("StringLiteral 64", number.ToString());
        Assert.Equal("StringLiteral 64 + 12", number.Plus(12).ToString());
    }

    [Fact]
    public void NumbersAreEqualOnlyWhenAllOfThemIs()
    {
        var number = new ProgramNumber(ProgramNumberKind.Type, 7);

        Assert.True(number.Equals((object)new ProgramNumber(ProgramNumberKind.Type, 7)));
        Assert.False(number.Equals(new ProgramNumber(ProgramNumberKind.LastSubtype, 7)));
        Assert.False(number.Equals(new ProgramNumber(ProgramNumberKind.Type, 8)));
        Assert.False(number.Equals(number.Plus(1)));
        Assert.False(number.Equals((object)7));
    }

    // Zero says that the program has none, with something added too.
    [Fact]
    public void ZeroIsNone()
    {
        Assert.True(default(ProgramNumber).IsNone);
        Assert.True(new ProgramNumber(ProgramNumberKind.TypeObject, 0).Plus(8).IsNone);
        Assert.False(new ProgramNumber(ProgramNumberKind.TypeObject, 1).IsNone);
    }

    // An emitter that compared a number would keep the answer in code whose numbers change with the next compile.
    [Fact]
    public void ANumberCannotBeCompared()
    {
        var type = typeof(ProgramNumber);

        Assert.DoesNotContain(type.GetMethods(), method => method.Name.StartsWith("op_", StringComparison.Ordinal));
        Assert.Equal([typeof(IEquatable<ProgramNumber>)], type.GetInterfaces());
    }
}
