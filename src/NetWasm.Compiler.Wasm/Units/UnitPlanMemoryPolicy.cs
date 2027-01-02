// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

// The next build reads the plans whole, beside the module and the store: ones that would take much of the memory the compiler
// may use cost it more than they save.
internal sealed class UnitPlanMemoryPolicy : IUnitPlanSizePolicy
{
    private const int Share = 4;

    public bool Allows(long length) => length <= GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / Share;
}
