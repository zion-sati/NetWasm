// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IReturnedResultChecker
{
    // Whether a lowered method passes its result to a direct caller as the call's value (RuntimeAsync.CompleteReturning).
    bool Check(MethodInstanceModel method);
}
