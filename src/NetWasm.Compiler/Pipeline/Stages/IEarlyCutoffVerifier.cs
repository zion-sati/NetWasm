// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IEarlyCutoffVerifier
{
    // Under verification, throws where the module the cutoff patched is not the full compile's.
    void Verify(CompilerOptions options, EarlyCutoffEmission? cutoff, byte[] module);
}
