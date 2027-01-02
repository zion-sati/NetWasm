// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitPlanSizePolicy
{
    // Whether a compile may keep plans of so many bytes.
    bool Allows(long length);
}
