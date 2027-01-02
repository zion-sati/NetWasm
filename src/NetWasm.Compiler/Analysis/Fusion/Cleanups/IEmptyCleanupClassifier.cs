// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IEmptyCleanupClassifier
{
    // Whether the call runs a method without a single instruction to run where its receiver is an object of exactly the type.
    bool IsEmpty(CilInstruction call, CliTypeIdentity type);
}
