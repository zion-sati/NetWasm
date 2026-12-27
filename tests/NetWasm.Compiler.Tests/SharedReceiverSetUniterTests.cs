// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class SharedReceiverSetUniterTests
{
    private static readonly CliTypeIdentity One = Named("One");
    private static readonly CliTypeIdentity Two = Named("Two");
    private static readonly CliTypeIdentity Three = Named("Three");

    [Fact]
    public void ASetThatHoldsTheOtherIsTheirUnion()
    {
        var uniter = new SharedReceiverSetUniter(new EqualReceiverSetSharer());
        ImmutableHashSet<CliTypeIdentity> pair = [One, Two];

        Assert.Same(pair, uniter.Unite(pair, [One]));
        Assert.Same(pair, uniter.Unite(pair, []));
        Assert.Same(pair, uniter.Unite(pair, pair));
    }

    [Fact]
    public void EqualUnionsAreOneSet()
    {
        var uniter = new SharedReceiverSetUniter(new EqualReceiverSetSharer());
        ImmutableHashSet<CliTypeIdentity> pair = [One, Two];
        ImmutableHashSet<CliTypeIdentity> third = [Three];

        var union = uniter.Unite(pair, third);

        Assert.True(union.SetEquals([One, Two, Three]));
        Assert.Same(union, uniter.Unite(pair, third));
        Assert.Same(union, uniter.Unite([Three, One], [Two]));
        Assert.DoesNotContain(Two, uniter.Unite(third, [One]));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new SharedReceiverSetUniter(null!));
        var uniter = new SharedReceiverSetUniter(new EqualReceiverSetSharer());
        Assert.Throws<ArgumentNullException>(() => uniter.Unite(null!, []));
        Assert.Throws<ArgumentNullException>(() => uniter.Unite([], null!));
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(new("Test"), "Test", name, false);
}
