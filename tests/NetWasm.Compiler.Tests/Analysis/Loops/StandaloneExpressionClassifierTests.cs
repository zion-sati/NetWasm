// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Expressions that compute one value from nothing below them, and the ones that read below, leave no value or more than
// one, or hold an instruction whose effect the opcode does not give or that branches.
public sealed class StandaloneExpressionClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly MethodDefinitionModel Next = new(new(Assembly, 0x06000011), new(Assembly, 0x02000001), "Next", true,
        MethodSignatureModel.Create(CliValueKind.I4, []), 1);

    public static TheoryData<string, bool> Expressions() => new()
    {
        { "n", true },
        { "n - 1", true },
        { "n + n, by a dup", true },
        { "the rest of i + 3 < n", false },
        { "nothing", false },
        { "n and m", false },
        { "n, dropped", false },
        { "a call", false },
        { "n, then a branch on it", false },
        { "n, then a switch on it", false },
    };

    [Theory]
    [MemberData(nameof(Expressions))]
    public void StandsAloneOnlyWhenItComputesOneValueFromNothingBelow(string shape, bool standalone)
    {
        ImmutableArray<CilInstruction> expression = shape switch
        {
            "n" => [Argument(1)],
            "n - 1" => [Argument(1), Constant(1), Simple(CilOperation.Subtract)],
            "n + n, by a dup" => [Argument(1), Simple(CilOperation.Duplicate), Simple(CilOperation.Add)],
            "the rest of i + 3 < n" => [Constant(3), Simple(CilOperation.Add), Argument(1)],
            "nothing" => [],
            "n and m" => [Argument(1), Argument(2)],
            "n, dropped" => [Argument(1), Simple(CilOperation.Pop)],
            "a call" => [Instruction(CilOperation.Call, new CilOperand.MethodInstance(new(Next, CliTypeIdentity.Named(Assembly,
                "Fixture", "Plain", isValueType: false), [], Next.Signature)))],
            "n, then a branch on it" => [Argument(1), Argument(1), Instruction(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0))],
            _ => [Argument(1), Argument(1), Instruction(CilOperation.Switch, new CilOperand.SwitchTargets([0]))],
        };

        Assert.Equal(standalone, new StandaloneExpressionClassifier().IsStandalone(expression));
    }

    private static CilInstruction Argument(int index) => Instruction(CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Constant(int value) => Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Simple(CilOperation operation) => Instruction(operation, new CilOperand.None());

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
