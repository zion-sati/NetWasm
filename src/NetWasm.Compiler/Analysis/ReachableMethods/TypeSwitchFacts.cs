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

// What the comparisons with typeof add to an analysis: the types required with the method, each comparison's group, and the
// group of each instruction a comparison guards, by offset.
internal sealed record TypeSwitchFacts(
    ImmutableArray<CliTypeIdentity> RequiredTypes,
    ImmutableArray<TypeSwitchGroup> Groups,
    ImmutableDictionary<int, int> Offsets);
