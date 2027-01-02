// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>
/// An edited method's symbols, by the method's own: what its locations take now, those its version before took, which code
/// that still runs may report, and those free for its next version. So a method edited however often holds the symbols of
/// about two versions.
/// </summary>
public sealed record EditedMethodSymbols(int Method, ImmutableArray<StackTraceLocationSymbol> Locations,
    ImmutableArray<int> Retired, ImmutableArray<int> Free);
