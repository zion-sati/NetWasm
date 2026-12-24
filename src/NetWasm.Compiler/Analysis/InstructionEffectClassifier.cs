// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// What running an instruction can do that code after it could see, besides the stack values it pushes and the local
// it stores.
internal enum InstructionEffect
{
    // It computes, reads or writes the method's locals, arguments and stack, or branches, or reads what it cannot fault
    // on (NonThrowingReadEffectClassifier), and cannot throw.
    None,

    // A read of a static field, which runs its type's initializer first unless the type has none or is initialized
    // already: whoever asks decides, as only they know what ran before.
    StaticFieldRead,

    // Anything else: a store outside the locals and arguments, a call other than a pure one, an allocation, a read
    // through a reference or an address that may fault, a volatile access, a return or a throw, or an operation that can throw.
    Observable,
}

internal interface IInstructionEffectClassifier
{
    // The effect of the instruction at index, in the block starting at blockStart, given the stack each instruction
    // starts with.
    InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart);
}

// Which instructions do nothing later code can see but the values they leave. Integer division and remainder throw on
// a zero divisor and on the minimum value divided by -1, so only a constant divisor other than those leaves them
// unobservable; floating-point division and remainder never throw. Conversions without overflow checks never throw:
// a floating-point value out of an integer's range saturates (the Wasm trunc_sat forms). The checked forms, ckfinite,
// field and element reads (null and bounds checks), casts and calls other than the pure Math functions
// (PureMathCallClassifier), Unsafe.Add (address arithmetic) and a loop version's marks (VersionMarkReader) are observable. A volatile prefix is an instruction of its own,
// and observable, so the access it marks never goes without it.
internal sealed class InstructionEffectClassifier(
    IRuntimeIntrinsicRegistry intrinsics, IPureMathCallClassifier pureCalls, IVersionMarkReader marks, IIntegerConstantReader constants)
    : IInstructionEffectClassifier
{
    private static readonly FrozenSet<CilOperation> Computations = new[]
    {
        CilOperation.Nop, CilOperation.LoadArgument, CilOperation.StoreArgument, CilOperation.LoadLocal,
        CilOperation.StoreLocal,
        CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64,
        CilOperation.LoadNull, CilOperation.Duplicate, CilOperation.Pop, CilOperation.Add, CilOperation.Subtract,
        CilOperation.Multiply, CilOperation.BitwiseAnd, CilOperation.BitwiseOr, CilOperation.BitwiseXor,
        CilOperation.ShiftLeft, CilOperation.ShiftRightSigned, CilOperation.ShiftRightUnsigned, CilOperation.Negate,
        CilOperation.OnesComplement, CilOperation.ConvertInt32, CilOperation.ConvertInt32Unsigned,
        CilOperation.ConvertInt64, CilOperation.ConvertInt64Unsigned, CilOperation.ConvertNativeInt,
        CilOperation.ConvertNativeUInt, CilOperation.ConvertFloat32, CilOperation.ConvertFloat64,
        CilOperation.ConvertFloatUnsigned, CilOperation.CompareEqual,
        CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned,
        CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned, CilOperation.Branch,
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse, CilOperation.BranchIfEqual,
        CilOperation.BranchIfNotEqual, CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
        CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned,
        CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned, CilOperation.Switch,
        CilOperation.Select,
    }.ToFrozenSet();

    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));
    private readonly IVersionMarkReader _marks = marks ?? throw new ArgumentNullException(nameof(marks));
    private readonly IIntegerConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart)
    {
        ArgumentNullException.ThrowIfNull(entryStacks);
        var instruction = instructions[index];
        if (Computations.Contains(instruction.Operation)) return InstructionEffect.None;
        return instruction.Operation switch
        {
            CilOperation.Divide or CilOperation.Remainder or CilOperation.DivideUnsigned or CilOperation.RemainderUnsigned =>
                Floating(entryStacks[instruction.Offset][^1]) ||
                _constants.Read(instructions, index - 1) is { } divisor && divisor.First >= blockStart &&
                Divides(divisor.Value, instruction.Operation)
                    ? InstructionEffect.None
                    : InstructionEffect.Observable,
            CilOperation.ConvertNumeric when instruction.Operand is CilOperand.NumericConversion { Checked: false } =>
                InstructionEffect.None,
            CilOperation.LoadStaticField => InstructionEffect.StaticFieldRead,
            CilOperation.Call when instruction.Operand is CilOperand.MethodInstance { Value: var method } && !instruction.Suspends &&
                (_pureCalls.IsPure(method) || _marks.Read(instruction) > 0 ||
                 _intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) &&
                 intrinsic is RuntimeIntrinsic.UnsafeAdd) =>
                InstructionEffect.None,
            _ => InstructionEffect.Observable,
        };
    }

    private static bool Floating(CliValueKind kind) => kind is CliValueKind.F4 or CliValueKind.F8;

    // A constant divisor, pushed by an operand wholly in the division's block so that every path to the division brings
    // it (an ldc, or an ldc.i4 a conversion widens, as C# writes a long's `x / 10`), that is neither zero nor, for a
    // signed division, -1. A division never starts a method, as its operands come first.
    private static bool Divides(long divisor, CilOperation operation) =>
        divisor != 0 && (divisor != -1 || operation is CilOperation.DivideUnsigned or CilOperation.RemainderUnsigned);
}
