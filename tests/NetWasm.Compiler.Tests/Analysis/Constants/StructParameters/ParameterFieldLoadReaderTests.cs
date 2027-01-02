// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

namespace NetWasm.Compiler.Tests.Analysis.Constants.StructParameters;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ParameterFieldLoadReaderTests
{
    [Fact]
    public void OneLoadTakesTheAddress() =>
        Assert.Equal("0: 2", Read(CilOperation.Nop, CilOperation.LoadField, CilOperation.Return));

    [Fact]
    public void EachLoadOfAScalarizedCopyTakesItsOwn() =>
        Assert.Equal("0 1 5: 2 6 8", Read(CilOperation.Duplicate, CilOperation.LoadField, CilOperation.StoreLocal, CilOperation.Nop,
            CilOperation.Duplicate, CilOperation.LoadField, CilOperation.StoreLocal, CilOperation.LoadField, CilOperation.StoreLocal));

    // The address stays for something else, or what a load finds does.
    [Theory]
    [InlineData]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.Duplicate)]
    [InlineData(CilOperation.Duplicate, CilOperation.LoadField)]
    [InlineData(CilOperation.Duplicate, CilOperation.Call, CilOperation.StoreLocal, CilOperation.LoadField)]
    [InlineData(CilOperation.Duplicate, CilOperation.LoadField, CilOperation.Pop, CilOperation.LoadField)]
    [InlineData(CilOperation.Duplicate, CilOperation.LoadField, CilOperation.StoreLocal)]
    [InlineData(CilOperation.Duplicate, CilOperation.LoadField, CilOperation.StoreLocal, CilOperation.InitializeObject)]
    public void AnyOtherUseIsNoRead(params CilOperation[] following) => Assert.Equal(": ", Read(following));

    // The addresses' positions and the loads'.
    private static string Read(params CilOperation[] following)
    {
        var read = new ParameterFieldLoadReader().Read(
            [At(0, CilOperation.LoadArgumentAddress, 0), .. following.Select(static (operation, index) => Instruction(index + 1, operation))], 0);
        return $"{string.Join(' ', read.Addresses)}: {string.Join(' ', read.Loads)}";
    }
}
