// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IOlderImageKeeper
{
    // The assemblies' files as they were with the types that are gone in this compile: those the last compile kept, and its own
    // assemblies for what this one is the first without.
    ImmutableArray<OlderImage> Keep(CompilationInputs last, CompilationInputs current);
}
