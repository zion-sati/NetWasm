// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRunningMethodFinder
{
    // The methods of the running program whose bodies the edited definitions are: each definition's own, or its instantiations.
    // One the last build has no code for is an obstacle if that build or an edit since read it for a caller, which may hold what it does.
    // One of the solution that nobody read is left out.
    CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, EarlyCutoffRequest request,
        ProgramMetadataServices metadata);
}
