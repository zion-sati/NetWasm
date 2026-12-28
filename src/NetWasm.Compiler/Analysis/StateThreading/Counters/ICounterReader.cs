// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

internal interface ICounterReader
{
    // The numbers to have around the local at the uses given so that it holds what the code reads of it, or none where it is
    // no counter that is read less a number.
    ImmutableArray<CounterNumber> Read(CilMethodBody body, IReadOnlySet<int> entries, LocalUses uses);
}
