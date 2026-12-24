// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredExceptionIdentityValidatorTests
{
    private readonly StructuredExceptionIdentityValidator _validator = new();

    [Fact]
    public void RejectsAMissingMethod() => Assert.Throws<ArgumentNullException>(() => _validator.Validate(null!));

    [Fact]
    public void KnownParentlessTopLevelGroupsListedOnceAreAccepted()
    {
        var method = Method();

        _validator.Validate(With(method, Group(method)) with { TopLevelExceptionGroups = [new(0)] });
        _validator.Validate(method);
    }

    [Fact]
    public void ATopLevelGroupListedTwiceIsRejected()
    {
        var method = Method();
        var candidate = With(method, Group(method)) with { TopLevelExceptionGroups = [new(0), new(0)] };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(candidate));

        Assert.Contains("listed more than once", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownTopLevelGroupIsRejected()
    {
        var method = Method();
        var candidate = With(method, Group(method)) with { TopLevelExceptionGroups = [new(9)] };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(candidate));

        Assert.Contains("unknown or has a parent", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ATopLevelGroupWithAParentIsRejected()
    {
        var method = Method();
        var candidate = With(method, Group(method, parent: new(5))) with { TopLevelExceptionGroups = [new(0)] };

        var failure = Assert.Throws<InvalidOperationException>(() => _validator.Validate(candidate));

        Assert.Contains("unknown or has a parent", failure.Message, StringComparison.Ordinal);
    }
}
