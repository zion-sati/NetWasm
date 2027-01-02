// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes the program an analysis settled on, without its bodies, for the next compile.</summary>
internal interface IKeptProgramSerializer
{
    void Serialize(ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics, KeptProgramWriter writer);
}
