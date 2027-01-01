// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Any dispatched call but a final method's (a call the receiver's type decides, such as an intrinsic's, counts too).
internal sealed class ReceiverDependentCallClassifier : IReceiverDependentCallClassifier
{
    public bool DependsOnReceivers(MethodInstanceModel declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        return !declaration.Definition.IsVirtual || !declaration.Definition.IsFinal;
    }
}
