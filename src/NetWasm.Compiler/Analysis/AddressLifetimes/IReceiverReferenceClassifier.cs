// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal interface IReceiverReferenceClassifier
{
    // Whether a call of the method may leave its caller with a reference into the receiver.
    bool HandsOut(MethodInstanceModel method);
}
