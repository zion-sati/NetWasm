// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using System.Collections.Immutable;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// The rule each operation runs.
public sealed class InstructionStackEffectApplierTests
{
    [Fact]
    public void RunsTheRuleOfTheOperation()
    {
        var applier = new InstructionStackEffectApplier([new Pushes(CliValueKind.F4, CilOperation.Nop), new Pushes(CliValueKind.F8, CilOperation.Break, CilOperation.Pop)]);

        Assert.Equal("F4", Apply(applier, CilOperation.Nop));
        Assert.Equal("F8", Apply(applier, CilOperation.Break));
        Assert.Equal("F8", Apply(applier, CilOperation.Pop));
        Assert.Equal("Unhandled supported CIL operation Add.",
            Assert.Throws<InvalidOperationException>(() => Apply(applier, CilOperation.Add)).Message);
        Assert.Throws<InvalidOperationException>(() => Apply(applier, (CilOperation)int.MaxValue));
    }

    [Fact]
    public void AnOperationHasOneRule()
    {
        Assert.Throws<ArgumentException>(() => new InstructionStackEffectApplier([new Pushes(CliValueKind.F4, CilOperation.Nop), new Pushes(CliValueKind.F4, CilOperation.Nop)]));
        Assert.Throws<ArgumentNullException>(() => new InstructionStackEffectApplier(null!));
    }

    private static string Apply(InstructionStackEffectApplier applier, CilOperation operation) =>
        Run(applier.Apply, "", Body(CliValueKind.Void, 1, [], I(0, operation)));

    private sealed class Pushes(CliValueKind kind, params CilOperation[] operations) : IInstructionStackRule
    {
        public ImmutableArray<CilOperation> Operations { get; } = [.. operations];

        public void Apply(EvaluationStack stack) => stack.Push(kind);
    }
}
