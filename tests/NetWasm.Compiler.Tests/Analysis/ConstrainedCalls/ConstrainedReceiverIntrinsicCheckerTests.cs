// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedReceiverIntrinsicCheckerTests
{
    private static readonly MethodDefinitionModel Implementation = Method(11, 12);

    [Theory]
    [InlineData(RuntimeIntrinsic.EnumEquals)]
    [InlineData(RuntimeIntrinsic.EnumGetHashCode)]
    [InlineData(RuntimeIntrinsic.EnumCompareTo)]
    [InlineData(RuntimeIntrinsic.EnumHasFlag)]
    [InlineData(RuntimeIntrinsic.EnumGetTypeCode)]
    [InlineData(RuntimeIntrinsic.ValueTypeEquals)]
    [InlineData(RuntimeIntrinsic.ValueTypeGetHashCode)]
    public void AMethodWhoseEmitterReadsTheValueAtTheManagedPointerTakesTheReceiverByReference(RuntimeIntrinsic intrinsic) =>
        Assert.True(new ConstrainedReceiverIntrinsicChecker(new FixedIntrinsics((Implementation.Key, intrinsic))).Check(Implementation));

    [Fact]
    public void AnyOtherIntrinsicTakesTheBox() =>
        Assert.False(new ConstrainedReceiverIntrinsicChecker(new FixedIntrinsics((Implementation.Key, RuntimeIntrinsic.IntegerDivRem))).Check(Implementation));

    [Fact]
    public void AMethodThatIsNoIntrinsicTakesTheBox() =>
        Assert.False(new ConstrainedReceiverIntrinsicChecker(new FixedIntrinsics()).Check(Implementation));

    [Fact]
    public void RejectsAMissingRegistry() => Assert.Throws<ArgumentNullException>(() => new ConstrainedReceiverIntrinsicChecker(null!));
}
