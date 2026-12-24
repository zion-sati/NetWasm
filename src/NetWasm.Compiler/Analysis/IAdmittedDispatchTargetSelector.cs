// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Selects the targets each receiver-flow admission keeps of its slot use's.
internal interface IAdmittedDispatchTargetSelector
{
    ImmutableArray<DispatchTargetModel>[] Select(
        IReadOnlyList<ImmutableArray<DispatchTargetModel>> targets,
        IReadOnlyList<(int Use, ImmutableHashSet<CliTypeIdentity> Receivers)> admissions);
}
