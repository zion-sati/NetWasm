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

internal interface ITypeSwitchFactsBuilder
{
    TypeSwitchFacts Build(
        CilMethodBody body,
        TypeSwitchPartition? partition,
        ReachabilityInstructionAnalysis instructions,
        GroupedExceptions grouped,
        RemovedConstructions removed);
}
