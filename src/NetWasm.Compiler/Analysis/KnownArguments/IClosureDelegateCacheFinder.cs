// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IClosureDelegateCacheFinder
{
    // The places where a body takes the delegate a closure keeps, or makes and keeps it, in the order of the code.
    ImmutableArray<ClosureDelegateCache> Find(CilMethodBody body);
}
