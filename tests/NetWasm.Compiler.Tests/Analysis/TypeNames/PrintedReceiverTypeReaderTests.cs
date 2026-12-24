// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static KnownTypeNameFixtures;
using static PrintedReceiverFixtures;

public sealed class PrintedReceiverTypeReaderTests
{
    private readonly PrintedReceiverTypeReader _reader = new(new ObjectSymbols());

    [Fact]
    public void EachReceiverThatRunsObjectsToStringPrintsItsType() =>
        Assert.Equal([Known, Other], _reader.Read(Site("caller", 0, (Known, ObjectText), (Other, ObjectText))));

    // The flow admits receivers it did not find.
    [Fact]
    public void ReceiversNotAllFoundPrintUnknownTypes() =>
        Assert.Empty(_reader.Read(Site("caller", 0, (Known, ObjectText)) with { PreciseTargets = false }));

    [Fact]
    public void ACallNothingReachesPrintsNothing() => Assert.Empty(_reader.Read(Site("caller", 0)));

    [Fact]
    public void AReceiverWithItsOwnTextPrintsNoType() =>
        Assert.Empty(_reader.Read(Site("caller", 0, (Known, ObjectText), (Other, OwnText))));

    [Fact]
    public void ABoxedValuePrintsItself() => Assert.Empty(_reader.Read(Site("caller", 0,
        (CliTypeIdentity.Named(Home, "Fixture", "Value", true), ObjectText))));

    [Fact]
    public void AnotherMethodsCallPrintsNothing() =>
        Assert.Empty(_reader.Read(Site("caller", 0, (Known, ObjectText)) with { Declaration = Method(1, 3, "Equals") }));

    public static TheoryData<int> NotObjectsToString => [0, 1, 2];

    [Theory]
    [MemberData(nameof(NotObjectsToString))]
    public void AMethodThatIsNotObjectsToStringPrintsNoType(int other) =>
        Assert.Empty(_reader.Read(Site("caller", 0, (Known, other switch
        {
            0 => Method(1, 4, "GetText"),
            1 => Method(1, 5, "ToString", isStatic: true),
            _ => Method(1, 6, "ToString", isStatic: false, CliValueKind.ManagedReference),
        }))));

    [Theory]
    [InlineData(PrintedReceiverTypeReader.MaximumTypes, true)]
    [InlineData(PrintedReceiverTypeReader.MaximumTypes + 1, false)]
    public void MoreTypesThanTheNamesAreWorthAreLeft(int count, bool read) =>
        Assert.Equal(read ? count : 0, _reader.Read(Site("caller", 0,
            [.. Enumerable.Range(0, count).Select(static index => (Named("Fixture", $"Many{index}"), ObjectText))])).Length);

    [Fact]
    public void ASiteIsRequired() => Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
}
