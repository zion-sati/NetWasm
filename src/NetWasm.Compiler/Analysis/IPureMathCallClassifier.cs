// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IPureMathCallClassifier
{
    // Whether the call is a Math function of floating values that cannot throw.
    bool IsPure(MethodInstanceModel method);
}
