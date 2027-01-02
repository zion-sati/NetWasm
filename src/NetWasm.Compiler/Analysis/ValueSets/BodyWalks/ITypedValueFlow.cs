// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface ITypedValueFlow
{
    // A value goes to a location of the type, where the analysis follows it.
    void Flow(ValueWalk walk, ValueSlot value, ValueNodeKey target, CliTypeIdentity? type);
}
