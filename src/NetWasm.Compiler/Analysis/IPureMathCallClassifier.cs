// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IPureMathCallClassifier
{
    // Whether the call only computes a value from its arguments and cannot throw, as a Math function of floating values.
    bool IsPure(MethodInstanceModel method);
}
