// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RangeTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RangeTests;

// Method bodies of straight code over one argument or local.
internal static class RangeTestBodies
{
    private static readonly AssemblyIdentity Fixture = new("fixture");

    public static CilMethodBody Of(CliValueKind kind, params (CilOperation Operation, CilOperand Operand)[] code) =>
        new(new MethodDefinitionModel(new(Fixture, 0x06000001), new(Fixture, 0x02000002), "Run", true,
                new MethodSignatureModel(CliValueKind.I4, [kind, kind]), 1),
            4, [kind], [.. code.Select(static (step, index) => new CilInstruction(index, index + 1, step.Operation, step.Operand))])
        {
            LocalSignatureTypes = [CliTypeIdentity.FromStackKind(kind)],
        };

    public static (CilOperation, CilOperand) X { get; } = (CilOperation.LoadArgument, new CilOperand.Index(0));

    public static (CilOperation, CilOperand) Y { get; } = (CilOperation.LoadArgument, new CilOperand.Index(1));

    public static (CilOperation, CilOperand) Local { get; } = (CilOperation.LoadLocal, new CilOperand.Index(0));

    public static (CilOperation, CilOperand) Return { get; } = Do(CilOperation.Return);

    public static (CilOperation, CilOperand) Do(CilOperation operation) => (operation, new CilOperand.None());

    public static (CilOperation, CilOperand) Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static (CilOperation, CilOperand) Long(long value) => (CilOperation.LoadInt64, new CilOperand.ConstantI8(value));

    public static SlotRangeReader Comparisons() => new(new IntegerConstantReader(), new ArgumentKindReader());
}
