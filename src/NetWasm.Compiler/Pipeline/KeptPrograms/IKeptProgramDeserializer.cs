// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads the program the last compile kept.</summary>
internal interface IKeptProgramDeserializer
{
    ReachableProgram Deserialize(KeptProgramReader reader);
}
