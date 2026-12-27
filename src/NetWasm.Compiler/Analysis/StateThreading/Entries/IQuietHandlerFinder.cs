// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IQuietHandlerFinder
{
    // The finally and fault regions whose handlers do nothing the method can tell: they only move values between locals that
    // no code but such handlers reads.
    ImmutableArray<CilExceptionRegion> Find(CilMethodBody body);
}
