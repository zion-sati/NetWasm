// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// What a call of a method does with the memory its address arguments point into.
internal interface IAddressCallClassifier
{
    AddressCall Classify(MethodInstanceModel callee);
}
