// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum DefaultComparerCallPolicy
{
    // A call on EqualityComparer<T>.Default or Comparer<T>.Default is direct where Devirtualization makes calls direct.
    AsOtherCalls,
    // It is direct at every level: the library makes no comparer object.
    AlwaysDirect,
}
