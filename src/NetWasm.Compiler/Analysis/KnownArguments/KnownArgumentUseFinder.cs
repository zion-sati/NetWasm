// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal enum KnownArgumentUseKind
{
    // The receiver of a callvirt of a virtual or interface method.
    Receiver,
    // Tested by brtrue or brfalse.
    NullTest,
    // Compared with ldnull by ceq, or by cgt.un as its first operand (C#'s x != null).
    NullComparison,
    // Compared with ldnull by beq or bne.un.
    NullBranch,
    // Tested by isinst for the type Tested.
    TypeTest,
    // Read by GetType(), whose result is compared with typeof(Tested) (ComparedTypeUseFinder).
    TypeComparison,
    // Cast to the type Tested by castclass, or by an unbox.any of a reference type.
    Cast,
    // Passed to a direct call (a call, or a callvirt of a method that is not virtual) as its argument CalleeArgument,
    // as ldarg numbers the callee's arguments.
    PassedOn,
    // Decided with a constant: compared with ldc.i4 by a comparison or a two-operand branch, switched on as the first
    // test of a lowered switch (ILoweredSwitchTestReader), or first combined with ldc.i4 by one binary operation whose result
    // is decided so or tested by brtrue or brfalse. A constant argument folds such a use; an object has none.
    ConstantTest,
}

// One ldarg of the argument (Load) and the instruction that reads its value (Reader), by index in the body; Null is the
// ldnull a comparison reads beside it, Callee the method a call names, Tested the type a test, comparison or cast
// names.
internal readonly record struct KnownArgumentUse(
    KnownArgumentUseKind Kind,
    int Load,
    int Reader,
    int Null = -1,
    int CalleeArgument = -1,
    MethodInstanceModel? Callee = null,
    CliTypeIdentity? Tested = null);

internal interface IKnownArgumentUseFinder
{
    // The uses of an argument a fixed value can change, or default where the body takes the argument's address, so no
    // value read from it is known. A load read other than by the shapes above, or by more than one instruction, is no
    // use. Where the body stores to the argument, which value each use reads is the reader's to find (KnownValueBody).
    ImmutableArray<KnownArgumentUse> Find(
        CilMethodBody body,
        ValidatedControlFlowGraph validated,
        StackSlotOrigins origins,
        int argument);
}

internal sealed class KnownArgumentUseFinder(
    ICalledMethodResolver calledMethods,
    IBranchOperandCounter branches,
    ILoweredSwitchTestReader switchTests,
    ITypeTestReader typeTests) : IKnownArgumentUseFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IBranchOperandCounter _branches = branches ?? throw new ArgumentNullException(nameof(branches));
    private readonly ITypeTestReader _typeTests = typeTests ?? throw new ArgumentNullException(nameof(typeTests));
    private readonly ILoweredSwitchTestReader _switchTests = switchTests ?? throw new ArgumentNullException(nameof(switchTests));

    public ImmutableArray<KnownArgumentUse> Find(
        CilMethodBody body,
        ValidatedControlFlowGraph validated,
        StackSlotOrigins origins,
        int argument)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(origins);
        var uses = ImmutableArray.CreateBuilder<KnownArgumentUse>();
        var switches = new Lazy<IReadOnlyDictionary<int, int>>(() => _branches.Count(body.Instructions));
        for (var load = 0; load < body.Instructions.Length; load++)
        {
            var instruction = body.Instructions[load];
            if (instruction.Operand is not CilOperand.Index { Value: var index } || index != argument)
            {
                continue;
            }
            if (instruction.Operation == CilOperation.LoadArgumentAddress)
            {
                return default;
            }
            if (instruction.Operation == CilOperation.LoadArgument &&
                origins.ReadersOf(load) is { Count: 1 } readers &&
                Use(body, validated, origins, switches, load, readers.Single()) is { } use)
            {
                uses.Add(use);
            }
        }
        return uses.ToImmutable();
    }

    private KnownArgumentUse? Use(
        CilMethodBody body,
        ValidatedControlFlowGraph validated,
        StackSlotOrigins origins,
        Lazy<IReadOnlyDictionary<int, int>> switches,
        int load,
        int reader)
    {
        var instruction = body.Instructions[reader];
        if (!validated.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
        {
            return null;
        }
        var depth = stack.Length;
        switch (instruction.Operation)
        {
            case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                return new(KnownArgumentUseKind.NullTest, load, reader);
            case CilOperation.CompareEqual or CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual:
            case CilOperation.CompareGreaterThanUnsigned when origins.Producer(instruction.Offset, depth - 2) == load:
                var other = Other(origins, instruction, depth, load);
                // The null must be read by this instruction alone: one another path also reads stays where it is.
                if (other is { } comparand && body.Instructions[comparand].Operation == CilOperation.LoadNull)
                {
                    return origins.IsOnlyReadBy(comparand, reader)
                        ? new(instruction.Operation is CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual
                            ? KnownArgumentUseKind.NullBranch
                            : KnownArgumentUseKind.NullComparison, load, reader, comparand)
                        : null;
                }
                break;
            case CilOperation.Call or CilOperation.CallVirtual:
                return Call(origins, instruction, depth, load, reader);
            case CilOperation.IsInstance or CilOperation.CastClass or CilOperation.UnboxAny:
                return _typeTests.Read(instruction) is { } tested
                    ? new(instruction.Operation == CilOperation.IsInstance ? KnownArgumentUseKind.TypeTest : KnownArgumentUseKind.Cast,
                        load, reader, Tested: tested)
                    : null;
        }
        return DecidedByConstant(body, validated, origins, switches, load, reader) ||
            instruction.Operation is CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or
                CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or
                CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned &&
            IsConstant(body, Other(origins, instruction, depth, load)) &&
            origins.ReadersOf(reader) is { Count: 1 } next &&
            (body.Instructions[next.Single()].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ||
                DecidedByConstant(body, validated, origins, switches, reader, next.Single()))
                ? new(KnownArgumentUseKind.ConstantTest, load, reader)
                : null;
    }

    // Whether the reader decides on the value `producer` pushed with a constant: a comparison or two-operand branch with
    // ldc.i4 as its other operand, or the dup that heads a lowered switch. The reader is reachable (Use checks the load's
    // reader, and a reachable operation's reader is reachable), so it has an entry stack.
    private bool DecidedByConstant(
        CilMethodBody body,
        ValidatedControlFlowGraph validated,
        StackSlotOrigins origins,
        Lazy<IReadOnlyDictionary<int, int>> switches,
        int producer,
        int reader)
    {
        var instruction = body.Instructions[reader];
        return instruction.Operation switch
        {
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or CilOperation.BranchIfEqual or
                CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
                CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
                CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
                CilOperation.BranchIfLessThanOrEqualUnsigned =>
                IsConstant(body, Other(origins, instruction, validated.InstructionEntryStacks[instruction.Offset].Length, producer)),
            CilOperation.Duplicate => _switchTests.Read(body.Instructions, reader, switches.Value, first: true) is not null,
            _ => false,
        };
    }

    // The producer of the operand beside the one `producer` pushed, for an instruction that reads the top two values.
    private static int? Other(StackSlotOrigins origins, CilInstruction reader, int depth, int producer) =>
        origins.Producer(reader.Offset, depth - 2) == producer
            ? origins.Producer(reader.Offset, depth - 1)
            : origins.Producer(reader.Offset, depth - 2);

    private static bool IsConstant(CilMethodBody body, int? producer) =>
        producer is { } index && body.Instructions[index].Operation == CilOperation.LoadInt32;

    private KnownArgumentUse? Call(StackSlotOrigins origins, CilInstruction call, int depth, int load, int reader)
    {
        if (_calledMethods.Resolve(call) is not { } callee)
        {
            return null;
        }
        // The values the call reads, as ldarg numbers them in the callee: its receiver, then its parameters.
        var count = callee.ArgumentCount;
        for (var position = 0; position < count; position++)
        {
            if (origins.Producer(call.Offset, depth - count + position) != load)
            {
                continue;
            }
            if (call.Operation == CilOperation.CallVirtual && callee.Definition.IsVirtual)
            {
                return position == 0 ? new(KnownArgumentUseKind.Receiver, load, reader, Callee: callee) : null;
            }
            return new(KnownArgumentUseKind.PassedOn, load, reader, CalleeArgument: position, Callee: callee);
        }
        return null;
    }
}
