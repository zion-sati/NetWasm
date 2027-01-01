// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal interface ITargetPublicationClassifier
{
    // Whether a call leaves its roots to the branch of it that may collect (CallEmissionRequest.LeavesRootsToTargets).
    bool Leaves(InstructionEmissionRequest request, CallEmissionKind kind);
}
