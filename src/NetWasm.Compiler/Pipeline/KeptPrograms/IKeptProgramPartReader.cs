// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what the <see cref="IKeptProgramPartWriter"/> in its place wrote.</summary>
internal interface IKeptProgramPartReader
{
    // The program with this part as it was written.
    ReachableProgram Read(ReachableProgram program, KeptProgramReader reader);
}
