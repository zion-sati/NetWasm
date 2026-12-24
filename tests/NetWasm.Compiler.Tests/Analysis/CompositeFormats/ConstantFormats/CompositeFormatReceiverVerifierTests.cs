// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

public sealed class CompositeFormatReceiverVerifierTests
{
    private readonly CompositeFormatReceiverVerifier _verifier = new();

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void ABuilderCalledWithoutItsNullCheckMustBeNew(bool builder, bool created, bool allowed)
    {
        var scan = Scan([3],
            created ? Op(CilOperation.NewObject, 0) : Null(0), Text("{0}", 1), Null(2), Op(CilOperation.Call, 3),
            Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        Assert.Equal(allowed, _verifier.Verify(scan, 3, new(1, false, Builder: builder), 1));
    }

    [Fact]
    public void ACallvirtChecksItsBuilderItself()
    {
        var scan = Scan([], Null(0), Text("{0}", 1), Null(2), Op(CilOperation.CallVirtual, 3), Op(CilOperation.Return, 1));

        Assert.True(_verifier.Verify(scan, 3, new(1, false, Builder: true), 1));
    }

    [Fact]
    public void AProviderStandsBetweenTheBuilderAndTheFormat()
    {
        var scan = Scan([4], Op(CilOperation.NewObject, 0), Null(1), Text("{0}", 2), Null(3), Op(CilOperation.Call, 4),
            Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        Assert.True(_verifier.Verify(scan, 4, new(1, true, Builder: true), 2));
        Assert.False(_verifier.Verify(scan, 4, new(1, false, Builder: true), 2));
        // A receiver no one instruction pushed is not known to be new.
        Assert.False(_verifier.Verify(scan, 4, new(1, false, Builder: true), 9));
    }
}
