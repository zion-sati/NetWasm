// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// A call whose receiver is a local's address, and the method it calls.
internal sealed record LocalReceiverCall(CilInstruction Call, MethodInstanceModel Method)
{
    // As ManagedInliningRequest.InLoop and ManagedInliningRequest.ConditionsLoop.
    public bool InLoop { get; init; }

    public bool ConditionsLoop { get; init; }
}
