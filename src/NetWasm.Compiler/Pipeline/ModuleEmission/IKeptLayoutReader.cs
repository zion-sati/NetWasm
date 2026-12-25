// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IKeptLayoutReader
{
    // The layouts of a compile as answers to the queries that ask for them.
    UnitKeptLayouts Read(ManagedLayoutSnapshot layouts);
}
