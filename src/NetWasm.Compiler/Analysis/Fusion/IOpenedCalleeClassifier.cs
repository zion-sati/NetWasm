// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IOpenedCalleeClassifier
{
    // Whether to inline the callee to see what becomes of the object it is called on, though nothing says it lets it go.
    bool Opens(ObjectCall call, CliTypeIdentity exactType);
}
