// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// The type a local or argument is declared with; null where the body does not say.
internal static class SlotTypes
{
    public static CliTypeIdentity? Of(CilMethodBody body, Slot slot)
    {
        if (!slot.IsArgument)
        {
            return (uint)slot.Index < (uint)body.LocalSignatureTypes.Length ? body.LocalSignatureTypes[slot.Index] : null;
        }
        var parameters = body.Method.Signature.ParameterSignatureTypes;
        var index = body.Method.IsStatic ? slot.Index : slot.Index - 1;
        return (uint)index < (uint)parameters.Length ? parameters[index] : null;
    }
}
