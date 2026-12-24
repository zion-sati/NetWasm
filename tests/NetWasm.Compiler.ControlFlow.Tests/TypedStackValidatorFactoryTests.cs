// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.ControlFlow.Tests;

using static ControlFlowTestSupport;

public sealed class TypedStackValidatorFactoryTests
{
    // The decoder lowers a switch to comparisons, so none reaches the validator; every other operation has its stack rule.
    [Fact]
    public void EveryOperationHasAStackRuleExceptASwitch()
    {
        var body = Body(CliValueKind.Void, 8, [], I(0, CilOperation.Return));
        var graph = CreateGraphBuilder().Build(body);

        var unhandled = Enum.GetValues<CilOperation>().Where(operation =>
        {
            var one = new ControlFlowGraph(body, [new BasicBlock(0, 0, [I(0, operation)])], graph.Successors, graph.Predecessors,
                graph.ExceptionalSuccessors, graph.ExceptionalPredecessors, graph.ReachableBlocks);
            return Record.Exception(() => CreateValidator(new FakeProgram()).Validate(one)) is InvalidOperationException failure &&
                failure.Message.StartsWith("Unhandled supported CIL operation", StringComparison.Ordinal);
        });

        Assert.Equal([CilOperation.Switch], unhandled);
    }

    [Fact]
    public void FactoryRejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new TypedStackValidatorFactory(
                null!));
    }

    [Fact]
    public void FactoryCreatesAValidatorFromNarrowRepositories()
    {
        var program = new FakeProgram();

        Assert.NotNull(((ITypedStackValidatorFactory)new TypedStackValidatorFactory(
            new StackTypeCompatibilityValidator())).Create(
                program,
                program,
                program));
    }
}
