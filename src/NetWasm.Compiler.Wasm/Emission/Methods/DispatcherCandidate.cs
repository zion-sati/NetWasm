// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// One case of a dispatcher's branch table: the target it dispatches to and the exit or block that is its code.
internal sealed record DispatcherCandidate(
    int Target,
    StructuredDispatcherExit? Exit,
    StructuredDispatcherBlock? Block);

// A dispatcher's blocks in the order their cases are laid out, and whether the blocks' transitions form no cycle.
internal sealed record DispatcherBlockOrder(ImmutableArray<StructuredDispatcherBlock> Blocks, bool IsAcyclic);
