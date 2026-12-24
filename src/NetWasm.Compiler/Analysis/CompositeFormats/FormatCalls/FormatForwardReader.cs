// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;

// A params forwarder may first return the format for a null array, as `args is null ? format : string.Format(format,
// args)` does: a call that passes an array it builds reaches string.Format all the same.
internal sealed class FormatForwardReader(ICalledMethodResolver calledMethods) : IFormatForwardReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));

    public MethodInstanceModel? Read(CilMethodBody body, CompositeFormatCall shape)
    {
        ArgumentNullException.ThrowIfNull(body);
        var parameters = shape.Parameters;
        if (shape.Params && body.Instructions.Length == parameters + 6 &&
            Loads(body.Instructions[0], parameters - 1) &&
            body.Instructions[1] is { Operation: CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var nullTarget } } &&
            nullTarget == body.Instructions[parameters + 4].Offset &&
            Loads(body.Instructions[parameters + 4], parameters - 2) &&
            body.Instructions[parameters + 5].Operation == CilOperation.Return)
        {
            body = body with { Instructions = body.Instructions.Slice(2, parameters + 2) };
        }
        if (body.Instructions.Length != parameters + 2)
        {
            return null;
        }
        for (var index = 0; index < parameters; index++)
        {
            if (!Loads(body.Instructions[index], index))
            {
                return null;
            }
        }
        var call = body.Instructions[parameters];
        return call.Operation == CilOperation.Call && body.Instructions[parameters + 1].Operation == CilOperation.Return
            ? _calledMethods.Resolve(call)
            : null;
    }

    private static bool Loads(CilInstruction instruction, int parameter) =>
        instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } &&
        argument == parameter;
}
