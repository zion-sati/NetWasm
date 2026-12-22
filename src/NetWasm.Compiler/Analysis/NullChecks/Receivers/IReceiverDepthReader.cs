// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal interface IReceiverDepthReader
{
    // How deep beneath the top of the stack the object an instruction accesses lies; 0 where it accesses none.
    int Read(CilInstruction instruction);
}
