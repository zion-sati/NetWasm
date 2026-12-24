// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// What a fold reads and writes: the finished closure's comparisons with typeof, the type facts the program reads, the
// bodies it holds (each folded body replaces its source there), and the bodies the reductions rewrote, which this build
// analyzed in place of their sources.
internal sealed record TypeSwitchFoldRequest(
    TypeSwitchLedger Switches,
    RuntimeTypeFactReads Reads,
    IDictionary<EntityKey, ManagedMethodBody> Methods,
    IDictionary<string, ManagedMethodBody> ConstructedMethods,
    ImmutableDictionary<string, CilMethodBody>? RewrittenBodies);
