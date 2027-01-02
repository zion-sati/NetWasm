// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;

internal interface IReceiverCheckKeeper
{
    // The body of an instance method, checking its instance for null before it does anything its caller could see, or null
    // where that takes more than its first call making the check.
    CilMethodBody? Keep(CilMethodBody body);
}
