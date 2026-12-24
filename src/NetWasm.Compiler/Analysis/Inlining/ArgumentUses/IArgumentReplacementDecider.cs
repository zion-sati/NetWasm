// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ArgumentUses;

internal interface IArgumentReplacementDecider
{
    // Whether the body stores the argument or takes its address for more than a field read, which sees the caller's
    // slot, holding the same value.
    bool IsReplaced(CilMethodBody body, int argument);
}
