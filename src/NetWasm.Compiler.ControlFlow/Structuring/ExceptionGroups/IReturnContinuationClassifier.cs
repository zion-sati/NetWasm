// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Whether a continuation's code is straight-line blocks that end in a return.
internal interface IReturnContinuationClassifier
{
    bool Classify(StructuredSequenceDraft body);
}
