// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitAnswerTests
{
    [Fact]
    public void AnAnswerIsItsContentAndItsNumbers()
    {
        var answer = GivenAnswer.Of(1, 2, Numbers.Type(3), Numbers.Type(4));

        Assert.True(answer == GivenAnswer.Of(1, 2, Numbers.Type(3), Numbers.Type(4)));
        Assert.True(answer.Equals((object)GivenAnswer.Of(1, 2, Numbers.Type(3), Numbers.Type(4))));
        Assert.Equal(answer.GetHashCode(), GivenAnswer.Of(1, 2, Numbers.Type(3), Numbers.Type(4)).GetHashCode());
        UnitAnswer[] others = [GivenAnswer.Of(1, 3, Numbers.Type(3), Numbers.Type(4)), GivenAnswer.Of(1, 2, Numbers.Type(4), Numbers.Type(3)),
            GivenAnswer.Of(1, 2, Numbers.Type(3)), GivenAnswer.Of(1, 2), default];
        Assert.All(others, other => Assert.True(answer != other));
        Assert.False(answer.Equals("answer"));
    }

    // An answer never given is one without numbers.
    [Fact]
    public void NoAnswerHasNoNumbers()
    {
        Assert.Empty(default(UnitAnswer).Numbers);
        Assert.Equal(default, GivenAnswer.Of(0, 0));
        Assert.Equal(default(UnitAnswer).GetHashCode(), GivenAnswer.Of(0, 0).GetHashCode());
    }

    // Content alone would not say that a number moved.
    [Fact]
    public void AFingerprintOfNumbersIsRefused()
    {
        Assert.Throws<InvalidOperationException>(static () =>
        {
            var builder = new UnitFingerprintBuilder();
            builder.Add(Numbers.Type(3));
            return builder.Finish();
        });
    }

    // What a number is of, whether there is one and what is added to it are content; which one it is is not.
    [Fact]
    public void AMovedNumberLeavesTheContentAsItWas()
    {
        static UnitAnswer Of(Core.Numbering.ProgramNumber number)
        {
            var builder = new UnitFingerprintBuilder();
            builder.Add(number);
            return builder.Answer();
        }

        var answer = Of(Numbers.Type(3));

        Assert.Equal(answer.Fingerprint, Of(Numbers.Type(4)).Fingerprint);
        Assert.Equal([Numbers.Type(4)], Of(Numbers.Type(4)).Numbers);
        Assert.NotEqual(answer.Fingerprint, Of(Numbers.LastSubtype(3)).Fingerprint);
        Assert.NotEqual(answer.Fingerprint, Of(Numbers.Type(0)).Fingerprint);
        Assert.NotEqual(answer.Fingerprint, Of(Numbers.Type(3).Plus(1)).Fingerprint);
    }
}
