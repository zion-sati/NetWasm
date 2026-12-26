// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IProgramObstacleFinder
{
    // Why the program cannot take the running one's place, for the person who made the edit; null where it can.
    string? Find(CompilationInputs running, ReachableProgram program);
}
