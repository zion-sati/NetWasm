// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// The reductions that decide about each body by itself, its sites and the types the program allocates. A full compile runs them
/// among its others, and a method analyzed alone takes them too, but for the attribute queries, which read the types of all Type
/// objects of the program.
/// </summary>
internal sealed class BodyReductions(
    IReachableProgramReducer attributeQueries,
    IReachableProgramReducer methodLookups,
    IReachableProgramReducer directCalls)
{
    public IReachableProgramReducer AttributeQueries { get; } = attributeQueries;
    public IReachableProgramReducer MethodLookups { get; } = methodLookups;
    public IReachableProgramReducer DirectCalls { get; } = directCalls;

    // None for a core library without the interface, and where the settings leave the reduction out.
    public IReachableProgramReducer? DynamicCasts { get; init; }
    public IReachableProgramReducer? UnmatchedTypeTests { get; init; }
    public IReachableProgramReducer? SoleAllocatedTypes { get; init; }
}
