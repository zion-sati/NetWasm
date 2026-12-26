// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Finds what the bodies of a program name, for the compile that will not read them.</summary>
internal interface IKeptIdentityPlanner
{
    UnitQueryIdentities Plan(ReachableProgram program);
}
