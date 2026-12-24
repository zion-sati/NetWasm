// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal interface IArgumentWriteDecider
{
    // Whether the body stores the argument or takes its address.
    bool IsWritten(CilMethodBody body, int argument);
}
