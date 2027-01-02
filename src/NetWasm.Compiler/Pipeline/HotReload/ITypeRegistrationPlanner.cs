// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ITypeRegistrationPlanner
{
    // The calls that tell a running program's runtime of the types in the table at an address, and of the Type objects.
    ImmutableArray<PatchStartCall> Plan(int typeTable, ImmutableArray<TypeObjectRun> objects, RuntimeImportSelection imports);
}
