// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface ILaterAnsweredQueryClassifier
{
    // Whether the compiler answers the call itself, after this analysis: the callee's body does not say its result.
    bool Classify(MethodInstanceModel callee);
}
