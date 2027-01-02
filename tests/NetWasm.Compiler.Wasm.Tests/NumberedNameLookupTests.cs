// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

// A compiled method asks these by name, and the plans hold them by number.
public sealed class NumberedNameLookupTests
{
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(new("App"), "", "Point", isValueType: false);
    private static readonly EntityKey Run = new(new("App"), 0x06000001);

    [Fact]
    public void ATypeIsAMemberByItsNumber()
    {
        var membership = new NumberedTypeMembership(Numbers.Types(4));

        Assert.True(membership.Contains(new(Point, Numbers.Type(4))));
        Assert.False(membership.Contains(new(Point, Numbers.Type(5))));
    }

    [Fact]
    public void AMethodsLocationsAreFoundByItsNumber()
    {
        ImmutableArray<StackTraceLocationSymbol> symbols = [new(0, 8)];
        var lookup = new LocationSymbolLookup(ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty.Add(4, symbols));

        Assert.True(lookup.TryGetValue(new(Run, null, Numbers.TracedMethod(4)), out var found));
        Assert.Equal(symbols, found);
        Assert.False(lookup.TryGetValue(new(Run, null, Numbers.TracedMethod(5)), out _));
    }

    // A method no line of which is named has its own symbol.
    [Fact]
    public void AMethodWithoutLocationsIsItsOwnSymbol() =>
        Assert.Equal(Numbers.TracedMethod(4), StackTraceMethodLookups.None.ResolveSymbolId(new(Run, null, Numbers.TracedMethod(4)), 8));

    [Fact]
    public void MissingValuesAreRejected()
    {
        Assert.Throws<ArgumentNullException>("numbers", () => new NumberedTypeMembership(null!));
        Assert.Throws<ArgumentNullException>("symbols", () => new LocationSymbolLookup(null!));
    }
}
