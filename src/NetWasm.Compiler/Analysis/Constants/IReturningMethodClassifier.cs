// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IReturningMethodClassifier
{
    // Whether a call of the method may come back, as far as the method's body tells.
    bool Classify(MethodInstanceModel method);
}
