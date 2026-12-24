// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

// Bodies written by hand: instruction i is at offset i, so a branch target names the instruction it reaches.
internal static class StateMachineFixtures
{
    internal static readonly CilOperand None = new CilOperand.None();

    internal static CilOperand.BranchTarget To(int index) => new(index);

    internal static CilOperand.ConstantI4 Constant(int value) => new(value);

    internal static CilOperand.Index Slot(int index) => new(index);

    internal static ImmutableArray<CilInstruction> Code(params (CilOperation Operation, CilOperand Operand)[] instructions) =>
        [.. instructions.Select(static (instruction, index) => new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand))];

    internal static Dictionary<int, int> Positions(ImmutableArray<CilInstruction> body) =>
        body.Select(static (instruction, index) => (instruction.Offset, index)).ToDictionary();

    // The state read at 0, its test from 1, and targets at the end.
    internal static ImmutableArray<CilInstruction> Read(params (CilOperation Operation, CilOperand Operand)[] test) =>
        Code([(CilOperation.LoadLocal, Slot(0)), .. test, (CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Nop, None),
            (CilOperation.Return, None)]);

    // The decoder's switch chain: `dup; ldc.i4 c; bne.un next; pop; br case` per case, then `pop`.
    internal static (CilOperation, CilOperand)[] Chain(int first, params (int Constant, int Case)[] cases)
    {
        var links = new List<(CilOperation, CilOperand)>();
        var at = first;
        foreach (var (constant, target) in cases)
        {
            links.AddRange([(CilOperation.Duplicate, None), (CilOperation.LoadInt32, Constant(constant)),
                (CilOperation.BranchIfNotEqual, To(at + 5)), (CilOperation.Pop, None), (CilOperation.Branch, To(target))]);
            at += 5;
        }
        links.Add((CilOperation.Pop, None));
        return [.. links];
    }

    // The branch the read's test became, or null when it went.
    internal static CilOperand? Branched(MoveNextRewrite rewrite) =>
        rewrite.Replaced.TryGetValue(0, out var elements)
            ? Assert.IsType<CilBodyElement.Instruction>(Assert.Single(elements)).Operand
            : null;

    internal static IEnumerable<int> Marked(bool[] positions) =>
        Enumerable.Range(0, positions.Length).Where(position => positions[position]);

    internal static CilOperand Calls(string name, CliTypeIdentity? declaring = null) =>
        new CilOperand.MethodInstance(Method(name, declaring: declaring));

    internal static readonly CliTypeIdentity Builder = Struct("AsyncTaskMethodBuilder", "System.Runtime.CompilerServices");

    // An await of a task: the state is local 0, the awaiter local 1, the awaitable's temporary local 2.
    // 0 stloc 2; 1 ldloca 2; 2 call GetAwaiter; 3 stloc 1; 4 ldloca 1; 5 call IsCompleted; 6 brtrue 15;
    // 7 ldarg.0; 8 ldc 0; 9 dup; 10 stloc 0; 11 ldloca 1; 12 call AwaitUnsafeOnCompleted; 13 leave 18; 14 nop;
    // 15 ldarg.0; 16 ldloca 1; 17 call GetResult; 18 ret.
    internal static ImmutableArray<CilInstruction> Awaiting(CliTypeIdentity awaitable) => Code(
        (CilOperation.StoreLocal, Slot(2)), (CilOperation.LoadLocalAddress, Slot(2)), (CilOperation.Call, Calls("GetAwaiter", awaitable)),
        (CilOperation.StoreLocal, Slot(1)), (CilOperation.LoadLocalAddress, Slot(1)), (CilOperation.Call, Calls("get_IsCompleted")),
        (CilOperation.BranchIfTrue, To(15)), (CilOperation.LoadArgument, Slot(0)), (CilOperation.LoadInt32, Constant(0)),
        (CilOperation.Duplicate, None), (CilOperation.StoreLocal, Slot(0)), (CilOperation.LoadLocalAddress, Slot(1)),
        (CilOperation.Call, Calls("AwaitUnsafeOnCompleted", Builder)), (CilOperation.Leave, To(18)), (CilOperation.Nop, None),
        (CilOperation.LoadArgument, Slot(0)), (CilOperation.LoadLocalAddress, Slot(1)), (CilOperation.Call, Calls("GetResult")),
        (CilOperation.Return, None));

    internal static readonly AwaitSuspension Suspension = new(7, 1, 15, 16);

    internal static ImmutableArray<CilInstruction> With(ImmutableArray<CilInstruction> code, int index, CilOperation operation, CilOperand? operand = null) =>
        code.SetItem(index, code[index] with { Operation = operation, Operand = operand ?? None });
}
