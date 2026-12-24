// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Creates the planner of stubs' struct layouts for the structs a source describes.
internal interface INativeStructLayoutPlannerFactory
{
    INativeStructLayoutPlanner Create(INativeStructSource structs);
}
