// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// The types the original body's reachable code constructed that the optimized body does not, with those only a comparison's
// guarded code constructed by the type the comparison names.
internal sealed record RemovedConstructions(
    ImmutableArray<CliTypeIdentity> Unguarded,
    ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> Guarded);
