// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// Which of a method's comparisons with typeof fold once the closure finished, and which stay.
public sealed class TypeSwitchClosedGroupFinderTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");
    private static readonly CliTypeIdentity Z = Named("Z");

    private readonly TypeSwitchClosedGroupFinder _finder = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var ledger = new TypeSwitchLedger();
        var method = Filed(ledger, Group(X));

        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, method, ledger));
        Assert.Throws<ArgumentNullException>(() => _finder.Find("M", null!, ledger));
        Assert.Throws<ArgumentNullException>(() => _finder.Find("M", method, null!));
    }

    [Fact]
    public void AGroupThatNeverOpenedFolds()
    {
        var ledger = new TypeSwitchLedger();
        var group = Group(X);

        var found = _finder.Find("M", Filed(ledger, group), ledger);

        Assert.Equal([group], found.Closed);
        Assert.Empty(found.Open);
    }

    [Fact]
    public void AGroupThatOpenedStays()
    {
        var ledger = new TypeSwitchLedger();
        var method = Filed(ledger, Group(X));
        ledger.Open(method, 0);

        var found = _finder.Find("M", method, ledger);

        Assert.Empty(found.Closed);
        Assert.Equal([X], found.Open);
    }

    // The inner comparison's type can be made, but the code holding it is erased with the outer arm.
    [Fact]
    public void AGroupInsideOneThatNeverOpenedGoesWithIt()
    {
        var ledger = new TypeSwitchLedger();
        ledger.See(Y);
        var outer = Group(X);

        var found = _finder.Find("M", Filed(ledger, outer, Group(Y, parent: 0)), ledger);

        Assert.Equal([outer], found.Closed);
        Assert.Empty(found.Open);
    }

    [Fact]
    public void AGroupInsideOneThatOpenedFoldsWhenItNeverOpened()
    {
        var ledger = new TypeSwitchLedger();
        var inner = Group(Y, parent: 0);
        var method = Filed(ledger, Group(X), inner);
        ledger.Open(method, 0);

        var found = _finder.Find("M", method, ledger);

        Assert.Equal([inner], found.Closed);
        Assert.Equal([X], found.Open);
    }

    [Fact]
    public void TheGroupsKeepTheirOrder()
    {
        var ledger = new TypeSwitchLedger();
        var first = Group(X);
        var third = Group(Z);
        var method = Filed(ledger, first, Group(Y), third);
        ledger.Open(method, 1);

        var found = _finder.Find("M", method, ledger);

        Assert.Equal([first, third], found.Closed);
        Assert.Equal([Y], found.Open);
    }

    [Fact]
    public void AGroupThatNeverOpenedThoughItsTypeCanBeMadeFails()
    {
        var ledger = new TypeSwitchLedger();
        ledger.See(X);
        var method = Filed(ledger, Group(X));
        ledger.Opening.Clear();

        var failure = Assert.Throws<InvalidOperationException>(() => _finder.Find("Fixture.Owner::M", method, ledger));

        Assert.Contains("The comparison with typeof(" + X.CanonicalName + ") in Fixture.Owner::M never opened", failure.Message,
            StringComparison.Ordinal);
    }

    private static TypeSwitchMethod Filed(TypeSwitchLedger ledger, params TypeSwitchGroup[] groups)
    {
        var analysis = MethodAnalysis(groups);
        ledger.File(analysis);
        return ledger.Methods[analysis.Method.CanonicalName];
    }
}
