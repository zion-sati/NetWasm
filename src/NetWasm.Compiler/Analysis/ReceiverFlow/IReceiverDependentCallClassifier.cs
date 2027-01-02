// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal interface IReceiverDependentCallClassifier
{
    // Whether the targets of a dispatched call of this declaration may depend on what reaches it.
    bool DependsOnReceivers(MethodInstanceModel declaration);
}
