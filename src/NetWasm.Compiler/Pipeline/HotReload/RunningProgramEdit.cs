// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>An edited program that is to take the running one's place: what the last compile read, the program it made, and the edited one.</summary>
internal sealed record RunningProgramEdit(CompilationInputs Previous, RunningProgram Running, ReachableProgram Program);
