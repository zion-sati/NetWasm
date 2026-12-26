// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRunningMethodFinder
{
    // The methods of the running program whose bodies the edited definitions are: each definition's own, or its instantiations.
    // A definition the program does not have as a method of its own is an obstacle: its callers may hold what it does, as they
    // hold a constant string a method returns.
    CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, CompilationInputs previous,
        ProgramMetadataServices metadata);
}
