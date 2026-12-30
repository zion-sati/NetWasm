// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.StructComparisons;

public sealed class StructComparisonResolverTests
{
    [Theory]
    [InlineData(RuntimeIntrinsic.ValueTypeEquals, StructComparison.Equality)]
    [InlineData(RuntimeIntrinsic.ValueTypeGetHashCode, StructComparison.HashCode)]
    [InlineData(RuntimeIntrinsic.StringLength, null)]
    [InlineData(null, null)]
    public void OnlyTheTwoMethodsOfAStructCompareItsFields(RuntimeIntrinsic? intrinsic, StructComparison? expected) =>
        Assert.Equal(expected, new StructComparisonResolver(new Intrinsics(intrinsic)).Resolve(Method()));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("intrinsics", () => new StructComparisonResolver(null!));
        Assert.Throws<ArgumentNullException>("method", () => new StructComparisonResolver(new Intrinsics(null)).Resolve(null!));
    }

    private static MethodInstanceModel Method() =>
        ExpansionFixtures.Instance("Any", CliTypeIdentity.Named(ExpansionFixtures.Assembly, "System", "ValueType", isValueType: false), 0x06000001);

    private sealed class Intrinsics(RuntimeIntrinsic? known) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = known.GetValueOrDefault();
            return known is not null;
        }
    }
}
