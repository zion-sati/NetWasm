// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ReturnContinuationClassifier : IReturnContinuationClassifier
{
    public bool Classify(StructuredSequenceDraft body) =>
        body.Regions is [.., StructuredBlockDraft last] &&
        last.Block.Terminator.Operation == CilOperation.Return &&
        body.Regions.All(region => region is StructuredBlockDraft);
}
