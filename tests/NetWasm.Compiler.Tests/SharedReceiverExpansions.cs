// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The expansions of a compile, with the sets they share, as the analyzer's factory puts them together.
internal static class SharedReceiverExpansions
{
    public static ReplayedExpansions Create(bool verifies, Func<Func<CliTypeIdentity, FlowBound, bool>>? freshWithin = null) =>
        new(verifies, new EqualReceiverSetSharingFactory(), freshWithin);
}
