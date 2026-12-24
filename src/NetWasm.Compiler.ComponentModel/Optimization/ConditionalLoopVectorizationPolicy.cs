// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum ConditionalLoopVectorizationPolicy
{
    Disabled,
    // A counted loop over elements with one condition, such as a search, a count or a sum of some elements, first runs a
    // Vector128 of iterations at a time.
    OneCondition,
}
