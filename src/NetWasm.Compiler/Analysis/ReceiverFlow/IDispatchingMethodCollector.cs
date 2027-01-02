// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal interface IDispatchingMethodCollector
{
    // The methods that have a call whose targets depend on its receivers, in this round's program or in an earlier one's.
    IReadOnlySet<string> Collect(ReachableProgram program);
}
