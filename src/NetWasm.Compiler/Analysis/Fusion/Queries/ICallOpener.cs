// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface ICallOpener
{
    // The body with the callees of the calls, given by offset, in it, or null where they stay calls.
    CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls);
}
