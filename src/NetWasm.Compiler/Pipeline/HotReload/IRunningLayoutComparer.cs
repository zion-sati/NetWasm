// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningLayoutComparer
{
    // A type or field both programs have and lay out differently, or null: the running program's objects are as it laid them out.
    string? Difference(UnitKeptLayouts running, UnitKeptLayouts compiled);
}
