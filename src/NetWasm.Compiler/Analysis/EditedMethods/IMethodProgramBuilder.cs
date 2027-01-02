// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Builds the program of one method, for reductions that decide about a body by its sites and the types a program allocates.</summary>
internal interface IMethodProgramBuilder
{
    ReachableProgram Build(ManagedMethodBody method, AnalyzedSites sites, IReadOnlyCollection<CliTypeIdentity> allocatedTypes);
}
