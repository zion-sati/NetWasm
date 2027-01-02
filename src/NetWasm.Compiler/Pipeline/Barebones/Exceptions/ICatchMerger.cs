// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

internal interface ICatchMerger
{
    // clauses: the catches of one try, in their order. Each has its releases.
    void Merge(CatchDraft draft, ImmutableArray<int> clauses, ThrownExceptionMethods methods);
}
