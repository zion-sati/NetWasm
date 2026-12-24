// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structured.Targets;
using Xunit;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.Targets.TargetFixtures;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

public sealed class StructuredBlockTableValidatorTests
{
    private readonly StructuredBlockTableValidator _validator = new();

    [Fact]
    public void AcceptsExitsThatNameTheMethodsBlocks()
    {
        _validator.Validate(Method(
            new StructuredFallthroughExit(Id(1)), Jump(2), Condition(3, 4), Leave(5), new StructuredFallthroughExit(null),
            Return, new StructuredTerminalExit(I(0, CilOperation.Throw)), new StructuredTerminalExit(I(0, CilOperation.Rethrow)),
            EndFinally, new StructuredTerminalExit(I(0, CilOperation.EndFilter))));
    }

    [Fact]
    public void AnExitThatNamesNothingIsNotThisRules() => _validator.Validate(Method(new OtherExit()));

    [Fact]
    public void RejectsAnExitThatNamesNoBlock()
    {
        foreach (var exit in new[]
        {
            new StructuredFallthroughExit(Id(9)), Jump(9), Condition(9, 0), Condition(0, 9), Leave(9),
        })
        {
            Assert.Throws<InvalidOperationException>(() => _validator.Validate(Method(exit)));
        }
    }

    [Fact]
    public void RejectsATerminalExitThatDoesNotEndTheMethod() => Assert.Throws<InvalidOperationException>(
        () => _validator.Validate(Method(new StructuredTerminalExit(I(0, CilOperation.Add)))));

    [Fact]
    public void RejectsAnUnknownEntryAndAMisfiledBlock()
    {
        var method = Method(Return);

        Assert.Throws<InvalidOperationException>(() => _validator.Validate(method with { EntryBlock = Id(9) }));
        Assert.Throws<InvalidOperationException>(() => _validator.Validate(method with
        {
            Blocks = method.Blocks.SetItem(Id(1), method.Blocks[Id(0)]),
        }));
    }

    private sealed record OtherExit : StructuredBlockExit;
}
