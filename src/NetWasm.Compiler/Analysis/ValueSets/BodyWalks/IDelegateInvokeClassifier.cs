// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IDelegateInvokeClassifier
{
    // Whether a method is a delegate's Invoke, which runs what the delegate was made with.
    bool Classify(MethodInstanceModel callee);
}
