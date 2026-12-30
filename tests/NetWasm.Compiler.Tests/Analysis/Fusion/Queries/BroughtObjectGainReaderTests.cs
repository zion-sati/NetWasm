// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

// Bodies that make the objects named, each at the line of its query: 1 or 2.
public sealed class BroughtObjectGainReaderTests
{
    private static readonly ImmutableArray<ImmutableHashSet<int>> Owners = [[1], [2]];
    private readonly Made _made = new();

    private bool[] Gains(string body, string opened, string fused, string? replaced = null) =>
        [.. new BroughtObjectGainReader(new Replacer(replaced is null ? null : _made.By(replaced)), _made).Read(_made.By(body), _made.By(opened), _made.By(fused), Owners)];

    [Theory]
    [InlineData("1a", true)]
    [InlineData("1a 1b 1b", true)]
    [InlineData("1a 1a", false)]
    public void TheObjectsTheCallsBroughtMustGo(string fused, bool gains) => Assert.Equal(gains, Gains("1a", "1a 1a", fused)[0]);

    // A sequence and its enumerator, say: one of them left is as much code as before.
    [Theory]
    [InlineData("1b", false)]
    [InlineData("1a", false)]
    [InlineData("", true)]
    public void EveryClassTheCallsBroughtMustGo(string fused, bool gains) => Assert.Equal(gains, Gains("", "1a 1b", fused)[0]);

    // The bodies inlined after may bring more of a class the body makes, when the calls themselves brought none of it.
    [Fact]
    public void OnlyTheClassesTheCallsBroughtAreWeighed() => Assert.True(Gains("1a 1b", "1a 1a 1b", "1a 1b 1b 1b")[0]);

    // The body is only larger then, however many objects the fusions after it removed.
    [Fact]
    public void CallsThatBroughtNoObjectGainNothing() => Assert.False(Gains("1a", "1a", "")[0]);

    // What replacing alone takes out counts on neither side.
    [Fact]
    public void ObjectsThatGoInAnyCaseAreNotCounted() => Assert.True(Gains("1a", "1a 1a", "1a 1a", replaced: "")[0]);

    [Fact]
    public void AnObjectLeftOfOneQueryIsNotAnothers()
    {
        Assert.Equal([true, false], Gains("", "1a 2a", "2a"));
        Assert.Equal([false, true], Gains("", "1a 2a", "1a"));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = _made.By("");
        var reader = new BroughtObjectGainReader(new Replacer(null), _made);

        Assert.Throws<ArgumentNullException>("objects", () => new BroughtObjectGainReader(null!, _made));
        Assert.Throws<ArgumentNullException>("made", () => new BroughtObjectGainReader(new Replacer(null), null!));
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, body, body, Owners));
        Assert.Throws<ArgumentNullException>("opened", () => reader.Read(body, null!, body, Owners));
        Assert.Throws<ArgumentNullException>("fused", () => reader.Read(body, body, null!, Owners));
    }

    private sealed class Replacer(CilMethodBody? replaced) : INonEscapingAllocationReplacer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => replaced ?? body;
    }
}
