// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The C# compiler names the type in a prefix of the call. Where a class implements the method, as System.Enum does ToString, the call is
/// on a box of the value instead (ReferenceImplementationBoxEditBuilder), and without parameters the box is what the call finds on the
/// stack. A branch to the call may bring a box of another type.
/// </summary>
internal sealed class KnownReceiverReader(IBranchEntryChecker branches) : IKnownReceiverReader
{
    private readonly IBranchEntryChecker _branches = branches ?? throw new ArgumentNullException(nameof(branches));

    public CliTypeIdentity? Read(ImmutableArray<CilInstruction> instructions, int call) =>
        call > 0 && instructions[call - 1] is { Operand: CilOperand.TypeIdentity { Value: { IsValueType: true } type } } before &&
        (before.Operation == CilOperation.Constrained ||
            before.Operation == CilOperation.Box &&
            instructions[call].Operand is CilOperand.MethodInstance { Value.Definition: { IsStatic: false, ArgumentCount: 1 } } &&
            !_branches.IsEntered(instructions, call, call))
            ? type
            : null;
}
