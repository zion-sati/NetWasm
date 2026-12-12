// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RuntimeAsync;

// The runtime-async lowering's drop of what a throw interrupted (RuntimeAsync.DropInterrupted), at the start of each
// handler of a protected block that holds a direct or virtual call. A finally reached by a normal exit has nothing to
// drop: a call that returned to its caller took its request, and a call that suspended sent the frame down its
// suspension return, which leaves the finally without running it. Only the exceptional entry needs the drop.
internal sealed class RuntimeAsyncInterruptedDropClassifier : IUnwindOnlyInstructionClassifier
{
    public bool IsUnwindOnly(CilInstruction instruction) =>
        RuntimeAsyncVirtualRequest.IsRuntimeAsyncCall(instruction, "DropInterrupted");
}
