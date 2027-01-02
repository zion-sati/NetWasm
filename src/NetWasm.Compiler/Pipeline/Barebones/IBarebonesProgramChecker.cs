// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesProgramChecker
{
    // Fails a barebones compile that reaches code a barebones program may not have, naming every site.
    BarebonesProgramFacts Check(CompilationRun run, ProgramMetadata metadata);
}
