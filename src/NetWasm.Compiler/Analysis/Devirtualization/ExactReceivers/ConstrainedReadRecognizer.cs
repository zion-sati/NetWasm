// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// A local's address that only serves as the receiver of a constrained call
// on a reference type, which dereferences it; the call takes no arguments,
// so the address is the receiver and not a by-reference argument.
internal sealed class ConstrainedReadRecognizer(ICalledMethodResolver calledMethods) : IConstrainedReadRecognizer
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public bool IsRead(ImmutableArray<CilInstruction> instructions, StackSlotProducers producers, int address) =>
        address + 2 < instructions.Length &&
        instructions[address].Operation == CilOperation.LoadLocalAddress &&
        instructions[address + 1] is { Operation: CilOperation.Constrained, Operand: CilOperand.TypeIdentity { Value.IsValueType: false } } &&
        instructions[address + 2].Operation == CilOperation.CallVirtual &&
        _calledMethods.Resolve(instructions[address + 2]) is { Definition.IsStatic: false, Signature.ParameterTypes.IsEmpty: true } &&
        !producers.Enters(address + 1) && !producers.Enters(address + 2);
}
