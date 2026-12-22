// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Quotients;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Quotients;

// Bodies whose instructions are one byte each, so an offset is an index. Local 0 is the dividend and local 1 the divisor.
internal static class QuotientBodies
{
    public static readonly QuotientKey Signed = new(Local(0), Local(1), Unsigned: false);

    private static readonly AssemblyIdentity Assembly = new("Quotients");
    private static readonly MethodDefinitionModel Method = new(
        new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Divide", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    public static (CilOperation Operation, CilOperand? Operand) Return => (CilOperation.Return, null);

    public static CilMethodBody Body(params (CilOperation Operation, CilOperand? Operand)[] code) => new(Method, 4, [CliValueKind.I4, CliValueKind.I4],
        [.. code.Select((instruction, index) => new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))]);

    // The two locals, then the operation, whose result is dropped.
    public static (CilOperation Operation, CilOperand? Operand)[] Apply(CilOperation operation) =>
        [Load(0), Load(1), (operation, null), (CilOperation.Pop, null)];

    public static (CilOperation Operation, CilOperand? Operand)[] Store(int local) =>
        [(CilOperation.LoadInt32, new CilOperand.ConstantI4(7)), (CilOperation.StoreLocal, new CilOperand.Index(local))];

    public static (CilOperation Operation, CilOperand? Operand) Load(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    public static (CilOperation Operation, CilOperand? Operand) Branch(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));

    public static QuotientOperand Local(int local) => new(CilOperation.LoadLocal, local);

    public static ControlFlowGraph Graph(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);

    // Every operation of the body on the two locals, as the candidate reader finds them.
    public static QuotientCandidates Candidates(CilMethodBody body)
    {
        var divisions = new Dictionary<int, QuotientDivision>();
        var remainders = new Dictionary<int, QuotientKey>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operation == CilOperation.Divide) divisions.Add(instruction.Offset, new(Signed, CliValueKind.I4));
            if (instruction.Operation == CilOperation.Remainder) remainders.Add(instruction.Offset, Signed);
        }
        return new(divisions, remainders);
    }

    // Each instruction's stack, two integers unless given otherwise.
    public static ValidatedControlFlowGraph Validated(CilMethodBody body, ImmutableArray<CliValueKind>? stack = null, bool reached = true) =>
        new(Graph(body), ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, reached
            ? body.Instructions.ToImmutableDictionary(instruction => instruction.Offset, _ => stack ?? [CliValueKind.I4, CliValueKind.I4])
            : ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
}
