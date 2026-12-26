// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Proves a program that started from the last compile's against the one analyzed whole.</summary>
internal interface IKeptProgramVerifier
{
    // Throws where they differ.
    void Verify(ReachableProgram started, ReachableProgram whole, IRuntimeIntrinsicRegistry intrinsics);
}
