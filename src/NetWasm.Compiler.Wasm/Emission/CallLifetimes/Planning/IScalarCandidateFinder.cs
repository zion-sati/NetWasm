// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal interface IScalarCandidateFinder
{
    // The locals whose lifetime across a call the plan may preserve: none when the body keeps exact lifetimes.
    ImmutableHashSet<int> Find(StructuredMethodHeader header, ScalarCallPreservationPolicy policy);
}
