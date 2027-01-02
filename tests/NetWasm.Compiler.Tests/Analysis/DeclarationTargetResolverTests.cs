// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.SlotTargetFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class DeclarationTargetResolverTests
{
    private static readonly DispatchTargetModel Override = new(First, Again);

    [Theory]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.LoadVirtualFunction)]
    public void AVirtualCallRunsTheOverride(CilOperation operation) => Assert.Same(Override, Resolver(Override).Resolve(Site("a", Run, operation).Declaration, First));

    [Fact]
    public void AVirtualCallOnATypeWithoutOneHasNoTarget() => Assert.Null(Resolver(null).Resolve(Site("a", Run).Declaration, First));

    // The base.Equals of a struct that overrides Equals would call that override again, without end.
    [Fact]
    public void AnyOtherCallRunsTheMethodItNames() => Assert.Equal(new(First, Run), Resolver(Override).Resolve(Site("a", Run, CilOperation.Call).Declaration, First));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("overrides", static () => new DeclarationTargetResolver(null!));
        Assert.Throws<ArgumentNullException>("declaration", static () => Resolver(null).Resolve(null!, First));
        Assert.Throws<ArgumentNullException>("receiver", static () => Resolver(null).Resolve(Site("a", Run).Declaration, null!));
    }

    private static DeclarationTargetResolver Resolver(DispatchTargetModel? target) => new(EmissionFixtures.Fake<IDispatchTargetResolver>((_, _) => target));
}
