// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// The method inlining expands calls in: its body with what pushed each stack value, and the arguments and locals whose
// address the body takes for more than a field read.
internal sealed record InliningCaller(
    MethodInstanceModel Method,
    StackSlotProducers Producers,
    IReadOnlySet<(bool IsArgument, int Index)> Exposed)
{
    public CilMethodBody Body => Producers.Body;
}
