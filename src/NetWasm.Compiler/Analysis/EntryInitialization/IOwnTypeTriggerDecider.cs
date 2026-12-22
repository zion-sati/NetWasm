// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface IOwnTypeTriggerDecider
{
    // Whether invoking the method initializes the owner: it is the method's own precise type.
    bool Triggers(CilMethodBody body, StaticFieldOwner owner);
}
