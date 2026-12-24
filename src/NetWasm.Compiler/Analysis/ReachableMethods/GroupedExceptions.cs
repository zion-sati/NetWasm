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

// What a body's instructions can throw and its handlers that can run, by group: the part outside every comparison with
// typeof first, then the part each comparison guards (TypeSwitchPartition).
internal sealed record GroupedExceptions(
    ImmutableArray<ImmutableArray<ReachabilityExceptionRequirement>> Requirements,
    ImmutableArray<ImmutableArray<CilExceptionRegion>> Regions);
