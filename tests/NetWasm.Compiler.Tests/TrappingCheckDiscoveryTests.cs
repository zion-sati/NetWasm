// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests;

public sealed class TrappingCheckDiscoveryTests
{
    private static readonly CilInstruction Divide = new(0, 1, CilOperation.Divide, new CilOperand.None());

    [Fact]
    public void ACheckThatTrapsNeedsNoException()
    {
        var discovery = new TrappingCheckDiscovery();
        var body = ImplicitExceptionDiscoveryTests.BodyOf([Divide]);

        Assert.Empty(discovery.Discover(body, Divide));
        Assert.Throws<ArgumentNullException>(() => discovery.Discover(null!, Divide));
        Assert.Throws<ArgumentNullException>(() => discovery.Discover(body, null!));
    }

    [Theory]
    [InlineData(false, typeof(ImplicitExceptionDiscovery))]
    [InlineData(true, typeof(TrappingCheckDiscovery))]
    public void TheFactoryChoosesByWhetherChecksTrap(bool trap, Type discovery) =>
        Assert.IsType(discovery, new ImplicitExceptionDiscoveryFactory().Create(ValidationTestData.Methods(),
            ValidationTestData.Symbols(), EmissionFixtures.Fake<IRuntimeIntrinsicRegistry>((_, _) => null), trap));
}
