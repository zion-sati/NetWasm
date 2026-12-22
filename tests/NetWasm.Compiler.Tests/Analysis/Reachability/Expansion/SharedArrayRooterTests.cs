// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class SharedArrayRooterTests
{
    private static readonly CliTypeIdentity Element =
        CliTypeIdentity.Named(Assembly, "System", "SharedArrayElement", isValueType: false);

    private readonly ExpansionSession _closure = new();
    private readonly MethodInstanceModel _typeOf;

    public SharedArrayRooterTests()
    {
        _closure.World.Define("System.Array", 0, "TypeOf");
        _typeOf = _closure.World.ResolveMethodInstance(Assembly, 0x06000001, "TypeOf", 0);
    }

    [Fact]
    public void RootsTheSharedArraysAndGrowsWithThem()
    {
        var resolver = new Resolver(_typeOf);
        var rooter = new SharedArrayRooter(resolver);
        var vector = CliTypeIdentity.SzArray(Element);
        var matrix = CliTypeIdentity.Array(Element, 2);

        rooter.Root(_closure.Session, [Element]);
        Assert.Null(_closure.Ledger.SharedArrays);
        rooter.Root(_closure.Session, [vector, Element]);
        rooter.Root(_closure.Session, [vector]);
        Assert.Equal(1, resolver.Calls);
        rooter.Root(_closure.Session, [matrix, vector]);

        Assert.Equal(2, resolver.Calls);
        Assert.Equal(2, _closure.Ledger.SharedArrays!.Types.Length);
        Assert.Same(_typeOf, _closure.Ledger.SharedArrays.TypeOf);
        Assert.Contains(_typeOf.CanonicalName, _closure.Ledger.GeneratedCallees);
    }

    [Fact]
    public void RequiresTheResolver() => Assert.Throws<ArgumentNullException>(() => new SharedArrayRooter(null!));

    private sealed class Resolver(MethodInstanceModel typeOf) : ISharedArrayTypeOfResolver
    {
        public int Calls { get; private set; }

        public MethodInstanceModel Resolve()
        {
            Calls++;
            return typeOf;
        }
    }
}
