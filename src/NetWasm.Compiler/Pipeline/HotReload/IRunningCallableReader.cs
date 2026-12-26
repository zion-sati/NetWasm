// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningCallableReader
{
    // The methods delegates of the running program may call, as the edited program has them.
    CutoffFinding<MethodInstanceModel[]> Read(UnitProgramFacts program, EarlyCutoffRequest request, ProgramMetadataServices metadata);
}
