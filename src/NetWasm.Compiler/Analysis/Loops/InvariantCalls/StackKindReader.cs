// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class StackKindReader(ICalledMethodResolver calledMethods) : IStackKindReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    // Arithmetic leaves its last operand's kind, so a chain of it is walked back once and each instruction's kind kept.
    public CliValueKind Read(CallHoistingState state, int index)
    {
        var instructions = state.Instructions;
        var kinds = state.Kinds;
        var origin = index;
        while (kinds[origin] is null && instructions[origin].Operation is CilOperation.Add or CilOperation.Subtract or
            CilOperation.Multiply or CilOperation.Divide or CilOperation.Negate)
        {
            origin--;
        }
        var kind = kinds[origin] ?? Leaves(state, origin);
        for (var at = origin; at <= index; at++) kinds[at] = kind;
        return kind;
    }

    private CliValueKind Leaves(CallHoistingState state, int index) =>
        state.Instructions[index] switch
        {
            { Operation: CilOperation.LoadFloat32 or CilOperation.ConvertFloat32 } => CliValueKind.F4,
            { Operation: CilOperation.LoadFloat64 or CilOperation.ConvertFloat64 } => CliValueKind.F8,
            { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
                when (uint)local < (uint)state.Body.Locals.Length => state.Body.Locals[local],
            { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } =>
                Argument(state.Body, argument),
            { Operation: CilOperation.Call } when _calledMethods.Resolve(state.Instructions[index]) is { } target =>
                target.Signature.ReturnType,
            _ => CliValueKind.Unknown,
        };

    private static CliValueKind Argument(CilMethodBody body, int argument)
    {
        var parameters = body.Method.Signature.ParameterTypes;
        var index = body.Method.IsStatic ? argument : argument - 1;
        return (uint)index < (uint)parameters.Length ? parameters[index] : CliValueKind.Unknown;
    }
}
