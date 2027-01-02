// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Audit;

// Code that must never run, and what it means if it does: the instruction at the offset, or the code after it.
internal sealed record AuditStop(int Offset, string Message)
{
    public bool After { get; init; }
}

// A body with code that must never run.
internal sealed record AuditedBody(MethodInstanceModel Method, CilMethodBody Body, ImmutableArray<AuditStop> Stops);
