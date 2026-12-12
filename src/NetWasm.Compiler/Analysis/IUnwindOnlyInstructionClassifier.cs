// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Whether an instruction in a finally handler does work only when an exception leaves the protected block: on a normal
// exit it has nothing to do, so the copies a normal exit runs (FinallyCloner) leave it out. It takes nothing from the
// stack and leaves nothing on it.
internal interface IUnwindOnlyInstructionClassifier
{
    bool IsUnwindOnly(CilInstruction instruction);
}
