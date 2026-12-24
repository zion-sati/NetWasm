// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class BoundaryConversionCollectorTests
{
    private static readonly CliTypeIdentity Date = ImportFixtures.Named("System", "DateTime", true);

    [Fact]
    public void EachNeededConversionIsResolvedAndEnqueuedOnce()
    {
        var conversions = new NamedConversions();
        var enqueued = ImmutableArray.CreateBuilder<MethodInstanceModel>();
        var nullableDate = CliTypeIdentity.GenericInstantiation(
            ImportFixtures.Named("System", "Nullable`1", true), [Date]);

        var resolved = Collector(conversions).Collect(
            [
                new(ImportFixtures.Any, true),
                new(ImportFixtures.Integer, false),
                new(nullableDate, false),
                new(Date, false),
                new(ImportFixtures.Any, true),
            ],
            enqueued);

        Assert.Equal(["ToObject", "FromDateTime"], conversions.Asked);
        Assert.Equal(["ToObject", "FromDateTime"], [.. System.Linq.Enumerable.Select(enqueued, method => method.Definition.Name)]);
        Assert.Equal(2, resolved.Count);
        Assert.Equal(enqueued[1], resolved["FromDateTime"]);
    }

    [Fact]
    public void ABoundaryThatPassesNothingToConvertNeedsNoConversion()
    {
        var conversions = new NamedConversions();

        Assert.Empty(Collector(conversions).Collect([new(ImportFixtures.Integer, true)], ImmutableArray.CreateBuilder<MethodInstanceModel>()));
        Assert.Empty(conversions.Asked);
    }

    [Fact]
    public void CollaboratorsAreRequired() => Assert.Equal("conversions",
        Assert.Throws<ArgumentNullException>(() => new BoundaryConversionCollector(null!)).ParamName);

    private static BoundaryConversionCollector Collector(NamedConversions conversions) =>
        new BoundaryConversionCollector(conversions);
}
