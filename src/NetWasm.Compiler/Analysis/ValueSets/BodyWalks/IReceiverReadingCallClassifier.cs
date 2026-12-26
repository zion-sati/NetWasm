// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IReceiverReadingCallClassifier
{
    // Whether a call only reads the value it is made on, so an address it is made through goes nowhere.
    bool Classify(MethodInstanceModel callee);
}
