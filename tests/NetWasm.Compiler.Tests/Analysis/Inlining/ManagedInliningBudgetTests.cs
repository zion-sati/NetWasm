// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

public sealed class ManagedInliningBudgetTests
{
    private static readonly AssemblyIdentity Assembly = new("BudgetTests");
    private static readonly MethodDefinitionModel Definition = new(
        new(Assembly, 0x06000001), new(Assembly, 0x02000001), "M", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    private static readonly MethodInstanceModel Method = new(
        Definition, CliTypeIdentity.Named(Assembly, "", "Owner", false), [], Definition.Signature);

    // A body nothing was inlined into measures one past its furthest source offset, which inlined code keeps from the
    // call it replaced; its budget is 22 times .NET's JIT's estimate of its compile time, 60 plus 3 a byte.
    [Fact]
    public void MeasuresTheMethodsOwnIL()
    {
        var body = Body(
            new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()) { OriginalOffset = 99 },
            new CilInstruction(1, 2, CilOperation.Return, new CilOperand.None()) { OriginalOffset = 4 });

        Assert.Equal(new InliningCost(360, 22 * 360), ManagedInliningBudget.Of(body).Cost);
        Assert.Equal(new InliningCost(5, 6), ManagedInliningBudget.Of(body with { Inlining = new(5, 6) }).Cost);
        Assert.Throws<ArgumentNullException>(() => ManagedInliningBudget.Of(null!));
    }

    // The ceiling and the length refuse whatever the budget or the callee; the floor admits whatever is spent.
    [Theory]
    [InlineData(ManagedInliningBudget.MaximumInstructions + 1, 0, 200, false)]
    [InlineData(ManagedInliningBudget.MaximumInstructions, ManagedInliningBudget.MaximumLength + 1, 200, false)]
    [InlineData(ManagedInliningBudget.MaximumInstructions, ManagedInliningBudget.MaximumLength, 200, true)]
    [InlineData(ManagedInliningBudget.MinimumInstructions, ManagedInliningBudget.MaximumLength, 100, true)]
    [InlineData(ManagedInliningBudget.MinimumInstructions + 1, 0, 100, false)]
    public void BoundsTheMethodWhateverItsBudget(int instructions, int length, int ilBytes, bool admits)
    {
        var spent = ManagedInliningBudget.Of(Body() with { Inlining = new(1000, 1000) });

        Assert.Equal(admits, spent.Admits(1, Plan(ilBytes), instructions, length));
    }

    // Each inline spends -14 plus 2 a byte of the callee's IL, and the budget refuses one that would overspend it; a
    // callee that brings its budget adds its own estimate to both.
    [Fact]
    public void ChargesEachInline()
    {
        var budget = ManagedInliningBudget.Of(Body() with { Inlining = new(1000, 1028) });
        var over = ManagedInliningBudget.MinimumInstructions + 1;

        Assert.True(budget.Admits(0, Plan(21), over, over));
        budget.Charge(Plan(21));
        Assert.Equal(new InliningCost(1028, 1028), budget.Cost);
        Assert.False(budget.Admits(0, Plan(13), over, over));
        budget.Charge(Plan(129));
        Assert.Equal(new InliningCost(1028 + 447, 1028 + (22 * 447)), budget.Cost);
        Assert.True(budget.Admits(0, Plan(100), over, over));
        Assert.Throws<ArgumentNullException>(() => budget.Charge(null!));
        Assert.Throws<ArgumentNullException>(() => budget.Admits(0, null!, 0, 0));
    }

    private static ManagedInliningPlan Plan(int ilBytes) =>
        new(Method, Body(new CilInstruction(0, ilBytes, CilOperation.Return, new CilOperand.None()))) { ILBytes = ilBytes };

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(Definition, 1, [], instructions.Length == 0
            ? [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())]
            : [.. instructions]);
}
