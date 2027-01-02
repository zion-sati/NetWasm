// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Gives the calls that admit the same receivers one set of them.
internal interface IReceiverSetSharer
{
    ImmutableHashSet<CliTypeIdentity> Share(IReadOnlySet<CliTypeIdentity> receivers);
}
