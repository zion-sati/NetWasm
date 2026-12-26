// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IProgramQueryAnswerer
{
    // The bodies with each call of the query loading the answer, and what it decides folded, by canonical name.
    ImmutableDictionary<string, CilMethodBody> Answer(IEnumerable<ManagedMethodBody> callers, bool answer);
}
