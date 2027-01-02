// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

public interface IWholeProgramAnalyzer
{
    ReachableProgram Analyze(
        MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null,
        // Bodies the analysis starts from in place of the ones it would read, by canonical name.
        ImmutableDictionary<string, CilMethodBody>? startingBodies = null);
}
