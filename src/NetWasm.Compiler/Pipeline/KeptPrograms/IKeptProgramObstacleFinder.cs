// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Why the next compile cannot start from a program that this one analyzed.</summary>
internal interface IKeptProgramObstacleFinder
{
    // Null where it can.
    string? Find(CompilerOptions options);
}
