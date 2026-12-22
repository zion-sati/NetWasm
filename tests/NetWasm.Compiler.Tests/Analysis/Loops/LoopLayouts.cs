// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// In-memory bodies for the loop analyses: each instruction's offset is its index, so a branch names its target index.
internal static class LoopLayouts
{
    private static readonly MethodDefinitionModel Owner = new(new(ValidationTestData.Assembly, 0x06000001),
        new(ValidationTestData.Assembly, 0x02000001), "Loops", true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    public static (CilOperation, CilOperand) Op(CilOperation operation) => (operation, new CilOperand.None());

    public static (CilOperation, CilOperand) To(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    public static (CilOperation, CilOperand) Local(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    public static (CilOperation, CilOperand) Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static CilMethodBody Body(CilExceptionRegion[] regions, params (CilOperation Operation, CilOperand Operand)[] code) =>
        new(Owner, 2, [CliValueKind.I4],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))])
        {
            ExceptionRegions = [.. regions],
        };

    public static MethodBranchLayout LayoutOf(params (CilOperation Operation, CilOperand Operand)[] code) => LayoutOf([], code);

    public static MethodBranchLayout LayoutOf(CilExceptionRegion[] regions, params (CilOperation Operation, CilOperand Operand)[] code) =>
        new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(Body(regions, code));

    public static CilExceptionRegion Catch(int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        new(CilExceptionRegionKind.Catch, tryOffset, tryLength, handlerOffset, handlerLength, null, null);
}
