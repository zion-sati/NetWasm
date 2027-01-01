// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface IDispatcherExitClassifier
{
    // What the code of an exit of the dispatcher with these blocks does.
    DispatcherExitKind Classify(StructuredSequenceDraft exit, IReadOnlySet<int> blocks);
}
