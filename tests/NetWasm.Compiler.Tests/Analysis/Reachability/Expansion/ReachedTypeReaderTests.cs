// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class ReachedTypeReaderTests
{
    [Fact]
    public void ReadsTheDefinitionsAndTheConstructedTypes()
    {
        var closure = new ExpansionSession();
        var box = closure.World.Define("Test.Box");
        var array = CliTypeIdentity.SzArray(box.Identity);
        closure.Ledger.Types.Add(box.Key);
        closure.Ledger.ConstructedTypes.Add(array);

        Assert.Equal([box.Identity, array], new ReachedTypeReader(closure.World).Read(closure.Session));
    }

    [Fact]
    public void RequiresTheIdentities() => Assert.Throws<ArgumentNullException>(() => new ReachedTypeReader(null!));
}
