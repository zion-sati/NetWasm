// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The lowered switch chains and bodies the switch bit test tests share.
internal static class SwitchChainShapes
{
    private static readonly MethodDefinitionModel Method = new(
        new(new AssemblyIdentity("SwitchFixture"), 0x06000001), new(new AssemblyIdentity("SwitchFixture"), 0x02000001),
        "Classify", true, MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4), 1);

    // ldarg.0, then the lowering of `switch` over the targets, then the final pop.
    public static CilInstruction[] Chain(int start, int[] targets)
    {
        var instructions = new List<CilInstruction> { Instruction(start, CilOperation.LoadArgument, new CilOperand.Index(0)) };
        for (var index = 0; index < targets.Length; index++)
        {
            var at = start + 1 + index * 5;
            instructions.Add(Instruction(at, CilOperation.Duplicate, new CilOperand.None()));
            instructions.Add(Instruction(at + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(index)));
            instructions.Add(Instruction(at + 2, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(at + 5)));
            instructions.Add(Instruction(at + 3, CilOperation.Pop, new CilOperand.None()));
            instructions.Add(Instruction(at + 4, CilOperation.Branch, new CilOperand.BranchTarget(targets[index])));
        }
        instructions.Add(Instruction(start + 1 + targets.Length * 5, CilOperation.Pop, new CilOperand.None()));
        return [.. instructions];
    }

    public static CilInstruction Instruction(int offset, CilOperation operation, CilOperand operand) =>
        new(offset, offset + 1, operation, operand);

    public static CilMethodBody Body(CilInstruction[] instructions) => new(Method, 3, [CliValueKind.I4], [.. instructions])
    {
        LocalSignatureTypes = [CliTypeIdentity.Primitive("i4", CliValueKind.I4)],
    };
}
