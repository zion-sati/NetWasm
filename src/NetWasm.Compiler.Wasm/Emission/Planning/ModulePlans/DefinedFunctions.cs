// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// The functions the module defines before its generated helpers, in the order of their indices: the managed methods, the
// shared throw function that every implicit and explicit throw calls (unless the program throws nothing),
// ExceptionDispatchInfo's rethrow when it is reachable, the throw functions of a module that verifies its proofs
// (RuledOutExceptions), each delegate type's invoke function, each one's multicast function, and the shared virtual
// dispatch functions.
internal sealed record DefinedFunctions(
    ManagedDefinitionOrder Definitions,
    bool Throws,
    bool Rethrows,
    ImmutableArray<MethodInstanceModel> DelegateInvokes,
    ImmutableArray<SharedVirtualDispatchPlan> SharedVirtualDispatches)
{
    public bool VerifiesProofs { get; init; }
}
