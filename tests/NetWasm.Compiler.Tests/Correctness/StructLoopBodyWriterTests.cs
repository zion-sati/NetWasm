// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class StructLoopBodyWriterTests
{
    private readonly StructLoopBodyWriter _subject = new();

    // The programs would test less than they say if a form never came up.
    [Theory]
    [InlineData("p.ChangeAndThrow(i);")]
    [InlineData("p.Add(i);")]
    [InlineData("p.Deeper(i);")]
    [InlineData("p.ShortenAndThrow(i);")]
    [InlineData("p.Values[i]")]
    [InlineData("when (Seen(")]
    [InlineData("finally {")]
    [InlineData("Unsafe.Add(ref p.A,")]
    [InlineData("Unsafe.Add(ref p.D, -")]
    [InlineData("MemoryMarshal.CreateSpan(")]
    [InlineData("(&p.A)[")]
    [InlineData("StorePast(ref p.B,")]
    [InlineData("p.AddPastFirst(i);")]
    [InlineData("p.AddPastFirstInACall(i);")]
    public void EveryFormComesUp(string form)
    {
        var random = new DeterministicFuzzRandom(1);

        Assert.Contains(Enumerable.Range(0, 400), _ =>
            _subject.Write(random, new("int", HasValues: true)).Contains(form, StringComparison.Ordinal));
    }

    [Fact]
    public void AStructWithoutValuesIsNeverAskedForThem()
    {
        var random = new DeterministicFuzzRandom(1);

        Assert.DoesNotContain(Enumerable.Range(0, 400), _ =>
            _subject.Write(random, new("int", HasValues: false)) is var body &&
            (body.Contains("Values", StringComparison.Ordinal) || body.Contains("Shorten", StringComparison.Ordinal)));
    }

    [Fact]
    public void EveryLoopReadsTheStruct()
    {
        var random = new DeterministicFuzzRandom(1);

        Assert.All(Enumerable.Range(0, 400), _ => Assert.Contains("(int)p.", _subject.Write(random, new("long", HasValues: false))));
    }

    [Fact]
    public void ItNeedsNumbersAndAShape()
    {
        Assert.Throws<ArgumentNullException>("random", () => _subject.Write(null!, new("int", false)));
        Assert.Throws<ArgumentNullException>("shape", () => _subject.Write(new(1), null!));
    }
}
