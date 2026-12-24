// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

internal sealed class SlotDeclaredTypeReader(IArgumentTypeReader arguments) : ISlotDeclaredTypeReader
{
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public CliTypeIdentity? Read(CilMethodBody body, Slot slot)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!slot.IsArgument)
        {
            return (uint)slot.Index < (uint)body.LocalSignatureTypes.Length ? body.LocalSignatureTypes[slot.Index] : null;
        }
        if (body.MethodInstance is { } method)
        {
            return _arguments.Read(method, slot.Index);
        }
        var parameter = slot.Index - body.Method.FirstParameterArgument;
        var parameters = body.Method.Signature.ParameterSignatureTypes;
        return (uint)parameter < (uint)parameters.Length ? parameters[parameter] : null;
    }
}
