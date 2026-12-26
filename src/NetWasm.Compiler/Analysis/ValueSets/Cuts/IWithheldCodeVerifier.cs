// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// Fails the compile when a value of the finished program leads to a stop that replaced code.
internal interface IWithheldCodeVerifier
{
    void Verify(ReachableProgram program, ReachabilityRoots roots);
}
