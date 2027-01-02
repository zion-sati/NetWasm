// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class StructLoopMethodWriterTests
{
    private static readonly StructLoopShape _shape = new("short", HasValues: false);

    private readonly StructLoopMethodWriter _subject = new(new Bodies());

    [Fact]
    public void AMethodHasTheNameTheStructAndTheBodyItWasGiven()
    {
        var method = _subject.Write(new(1), _shape, "M7");

        Assert.Contains("private static unsafe int M7(QuadShort ", method);
        Assert.Contains("t = 77;", method);
        Assert.Contains("p.Look()", method);
    }

    [Theory]
    [InlineData("QuadShort p,")]
    [InlineData("QuadShort p = start;")]
    [InlineData("short* q = &p.A;")]
    [InlineData("ref short r = ref p.B;")]
    [InlineData("while (i < n) {")]
    [InlineData("do {")]
    [InlineData("round < 2")]
    [InlineData("round < 3")]
    [InlineData("when (Seen((int)p.B)) { t += ")]
    public void EveryFormComesUp(string form)
    {
        var random = new DeterministicFuzzRandom(1);

        Assert.Contains(Enumerable.Range(0, 300), index =>
            _subject.Write(random, _shape, "M" + index).Contains(form, StringComparison.Ordinal));
    }

    [Fact]
    public void ItNeedsABodyWriterNumbersAShapeAndAName()
    {
        Assert.Throws<ArgumentNullException>("bodies", () => new StructLoopMethodWriter(null!));
        Assert.Throws<ArgumentNullException>("random", () => _subject.Write(null!, _shape, "M"));
        Assert.Throws<ArgumentNullException>("shape", () => _subject.Write(new(1), null!, "M"));
        Assert.Throws<ArgumentException>("name", () => _subject.Write(new(1), _shape, " "));
    }

    private sealed class Bodies : IStructLoopBodyWriter
    {
        public string Write(DeterministicFuzzRandom random, StructLoopShape shape) => "t = 77;";
    }
}
