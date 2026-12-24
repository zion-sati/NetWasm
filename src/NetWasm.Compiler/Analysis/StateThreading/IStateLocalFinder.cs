// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateLocalFinder
{
    // The locals that can hold a state the method alone sets, each group a state with the locals it is copied to, in order.
    ImmutableArray<ImmutableArray<int>> Find(CilMethodBody body);
}
