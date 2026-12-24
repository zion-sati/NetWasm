// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class ReturnedResultCheckerTests
{
    private readonly ReturnedResultChecker _checker = new(new FakeSuspensions("Completing"));

    [Fact]
    public void PassesAReferenceResultOfACompletingMethodAsTheCallsValue() =>
        Assert.True(_checker.Check(Method("Completing", TaskOf(Reference))));

    [Theory]
    [InlineData("virtual")]
    [InlineData("suspends")]
    [InlineData("value result")]
    [InlineData("no result")]
    [InlineData("no task")]
    public void KeepsTheResultSlotOtherwise(string shape)
    {
        var method = shape switch
        {
            "virtual" => Method("Completing", TaskOf(Reference), isVirtual: true),
            "suspends" => Method("Run", TaskOf(Reference)),
            "value result" => Method("Completing", TaskOf(Integer)),
            "no result" => Method("Completing", Task()),
            _ => Method("Completing", Reference),
        };

        Assert.False(_checker.Check(method));
    }

    [Fact]
    public void RequiresItsCollaborators() => Assert.Throws<ArgumentNullException>(() => new ReturnedResultChecker(null!));
}
