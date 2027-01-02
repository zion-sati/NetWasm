// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

// A loaded compiler serves edits only, and leaves a full compile and its memory to the nwc that asked.
internal sealed class RefusingFullCompileAdmitter : IFullCompileAdmitter
{
    public void Admit() => throw new FullCompileNeededException();
}
