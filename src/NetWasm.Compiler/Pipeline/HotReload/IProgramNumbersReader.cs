// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IProgramNumbersReader
{
    // The numbers a hot-reload build's program knows its parts by, for a compile to take its place, given those it was
    // compiled with; none in another build.
    ProgramNumbers Read(WasmModuleEmissionResult placed, ManagedLayoutSnapshot layouts, ProgramNumbers given);
}
