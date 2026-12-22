// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

// AppendFormat called by call, not callvirt, has no null check on its builder, which a null builder would enter: C#
// calls it so only on a new object, which the helper's null check passes as the call does.
internal sealed class CompositeFormatReceiverVerifier : ICompositeFormatReceiverVerifier
{
    public bool Verify(CompositeFormatScan scan, int index, CompositeFormatCall call, int formatSlot)
    {
        var instruction = scan.Body.Instructions[index];
        return !call.Builder || instruction.Operation != CilOperation.Call ||
            scan.Origins.Producer(instruction.Offset, formatSlot - (call.Provider ? 2 : 1)) is { } receiver &&
            scan.Body.Instructions[receiver].Operation == CilOperation.NewObject;
    }
}
