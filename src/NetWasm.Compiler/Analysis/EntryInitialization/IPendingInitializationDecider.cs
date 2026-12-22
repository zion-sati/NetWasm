// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface IPendingInitializationDecider
{
    // Whether an access to the owner may still run an initializer: its type has one the entry does not check.
    bool IsPending(StaticFieldOwner owner, EntryInitializationState state);
}
