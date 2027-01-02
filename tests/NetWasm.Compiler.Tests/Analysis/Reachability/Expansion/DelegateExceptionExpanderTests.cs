// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class DelegateExceptionExpanderTests
{
    private readonly ExpansionSession _closure = new();

    public DelegateExceptionExpanderTests()
    {
        _closure.World.Define("System.ArgumentException");
        _closure.World.Define("System.OutOfMemoryException");
        _closure.World.Define(RuntimeExceptionGetters.TypeName, 0, "GetArgumentException", "GetOutOfMemoryException");
    }

    [Fact]
    public void AddsTheCombiningExceptionsOnceADelegateIsAllocated()
    {
        var callback = _closure.World.Define("Test.Callback").Identity;
        _closure.World.Delegates.Add(callback);
        _closure.Ledger.AllocatedTypes.Add(callback);

        new DelegateExceptionExpander(_closure.World).Expand(_closure.Session);

        Assert.Equal([ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Argument],
            System.Linq.Enumerable.Order(_closure.Ledger.ImplicitExceptions));
        Assert.Equal(3, _closure.Ledger.AllocatedTypes.Count);
    }

    // A program whose failed checks trap has none of the exceptions' types either.
    [Fact]
    public void AddsNothingToAProgramWhoseFailedChecksTrap()
    {
        var closure = new ExpansionSession(failedChecksTrap: true);
        var callback = closure.World.Define("Test.Callback").Identity;
        closure.World.Delegates.Add(callback);
        closure.Ledger.AllocatedTypes.Add(callback);

        new DelegateExceptionExpander(closure.World).Expand(closure.Session);

        Assert.Empty(closure.Ledger.ImplicitExceptions);
        Assert.Equal([callback], closure.Ledger.AllocatedTypes);
    }

    [Fact]
    public void AddsNothingWithoutADelegate()
    {
        _closure.Ledger.AllocatedTypes.Add(_closure.World.Define("Test.Box").Identity);

        new DelegateExceptionExpander(_closure.World).Expand(_closure.Session);

        Assert.Empty(_closure.Ledger.ImplicitExceptions);
    }

    [Fact]
    public void RequiresTheRecognizer() => Assert.Throws<ArgumentNullException>(() => new DelegateExceptionExpander(null!));
}
