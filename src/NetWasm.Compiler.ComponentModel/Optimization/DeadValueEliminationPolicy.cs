// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether a value nothing later reads is computed: arithmetic, conversions, divisions that cannot throw, pure Math
// calls and stores to locals and arguments no path reads go; calls, field and element reads and anything else that
// may throw or write memory stay.
public enum DeadValueEliminationPolicy
{
    Disabled,
    EffectFreeValues,
}
