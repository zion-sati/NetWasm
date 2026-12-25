// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Runs no flow: every dispatched call keeps the targets its declaring type admits.</summary>
internal sealed class NoReceiverFlowFactory : IClosureReceiverFlowFactory
{
    public ClosureReceiverFlow Create(ReachabilityLedger ledger, MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> exports, ReachabilityRoots roots) => ClosureReceiverFlow.None();
}
