// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes a part of the settled program, which the <see cref="IKeptProgramPartReader"/> in its place reads.</summary>
internal interface IKeptProgramPartWriter
{
    void Write(ReachableProgram program, KeptProgramWriter writer);
}
