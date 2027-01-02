// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

internal interface IWaitingStructDetector
{
    // Whether a struct the body loads whole is still on the stack at a branch or a call that does not take it.
    bool Detect(CilMethodBody body);
}
