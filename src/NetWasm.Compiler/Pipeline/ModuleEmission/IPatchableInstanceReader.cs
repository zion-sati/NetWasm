// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IPatchableInstanceReader
{
    // The program's instantiations of the assemblies' methods, by definition: what an edit of a generic method writes again.
    ImmutableArray<UnitMethodInstance> Read(ReachableProgram program, IReadOnlySet<string> assemblies);
}
