// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Tests;

public sealed class RecentResultsTests
{
    [Fact]
    public void TheResultOfTheSameSourceIsFoundOnce()
    {
        var recent = new RecentResults<string, object>();
        var source = new string('a', 1);
        var finds = 0;
        object Find(string from)
        {
            Assert.Same(source, from);
            finds++;
            return new object();
        }

        var first = recent.Get(source, Find);

        Assert.Same(first, recent.Get(source, Find));
        Assert.Equal(1, finds);
    }

    [Fact]
    public void AnEqualSourceIsAnotherSource()
    {
        var recent = new RecentResults<string, string>();

        Assert.Equal("first", recent.Get(new string('a', 1), static _ => "first"));
        Assert.Equal("second", recent.Get(new string('a', 1), static _ => "second"));
    }

    // With more sources than places, two of them share one.
    [Fact]
    public void ASourceWhosePlaceWasTakenIsFoundAgain()
    {
        var recent = new RecentResults<object, object>();
        var sources = Enumerable.Range(0, RecentResults<object, object>.Places + 1).Select(static _ => new object()).ToArray();
        var finds = 0;
        object Find(object from)
        {
            finds++;
            return Tuple.Create(from);
        }
        foreach (var source in sources) Assert.Same(source, ((Tuple<object>)recent.Get(source, Find)).Item1);
        Assert.Equal(sources.Length, finds);

        foreach (var source in sources) Assert.Same(source, ((Tuple<object>)recent.Get(source, Find)).Item1);

        Assert.InRange(finds, sources.Length + 1, 2 * sources.Length);
    }

    [Fact]
    public void AFailureIsNotRemembered()
    {
        var recent = new RecentResults<string, string>();

        Assert.Throws<InvalidOperationException>(() => recent.Get("a", static _ => throw new InvalidOperationException()));

        Assert.Equal("found", recent.Get("a", static _ => "found"));
    }

    [Fact]
    public void TheSourceAndTheFindAreRequired()
    {
        var recent = new RecentResults<string, string>();

        Assert.Throws<ArgumentNullException>("source", () => recent.Get(null!, static source => source));
        Assert.Throws<ArgumentNullException>("find", () => recent.Get("a", null!));
    }
}
