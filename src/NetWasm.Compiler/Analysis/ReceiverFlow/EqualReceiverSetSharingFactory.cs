// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal sealed class EqualReceiverSetSharingFactory : IReceiverSetSharingFactory
{
    public (IReceiverSetSharer Sets, IReceiverSetUniter Unions) Create()
    {
        var sets = new EqualReceiverSetSharer();
        return (sets, new SharedReceiverSetUniter(sets));
    }
}
