// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// In a program whose failed checks trap, no check creates an exception, so none needs an exception type.
internal sealed class TrappingCheckDiscovery : IImplicitExceptionDiscovery
{
    public ImmutableArray<ReachabilityExceptionRequirement> Discover(CilMethodBody body, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        return [];
    }
}
