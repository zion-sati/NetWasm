// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Adds one shared set of receivers to another: the set itself where it already holds them.
internal interface IReceiverSetUniter
{
    ImmutableHashSet<CliTypeIdentity> Unite(ImmutableHashSet<CliTypeIdentity> receivers,
        ImmutableHashSet<CliTypeIdentity> added);
}
