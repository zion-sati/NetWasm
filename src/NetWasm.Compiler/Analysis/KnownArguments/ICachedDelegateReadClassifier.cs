// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICachedDelegateReadClassifier
{
    // Whether every read of the static field goes on to make the delegate when it finds null, so no code can tell a field
    // that was filled from one that was not.
    bool OnlyCaches(CilOperand field);
}
