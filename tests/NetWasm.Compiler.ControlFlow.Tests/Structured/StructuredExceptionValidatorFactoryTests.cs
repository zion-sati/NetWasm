// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// The validator the factory composes checks identities, each group and reachability with the real actors.
public sealed class StructuredExceptionValidatorFactoryTests
{
    private static IStructuredExceptionValidator Validator() => new StructuredExceptionValidatorFactory().Create();

    [Fact]
    public void AMethodWhoseGroupsAreReachedIsAccepted()
    {
        var method = Method();
        var candidate = With(method, Group(method)) with { Body = Regions(0), TopLevelExceptionGroups = [new(0)] };

        Validator().Validate(candidate);
        Validator().Validate(method);
    }

    [Fact]
    public void AGroupNoRegionReachesIsRejected()
    {
        var method = Method();

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(With(method, Group(method))));

        Assert.Contains("unreachable exception group", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGroupWithAnInvalidRangeIsRejectedBeforeReachability()
    {
        var method = Method();

        var failure = Assert.Throws<InvalidOperationException>(() =>
            Validator().Validate(With(method, Group(method) with { TryLength = 0 })));

        Assert.Contains("invalid protected source range", failure.Message, StringComparison.Ordinal);
    }
}
