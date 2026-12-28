// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IPatchLedgerOpener
{
    // The ledger of a full compile whose edits may add to its module, or none: they have the rooms its program's numbers leave.
    PatchLedger? Open(CompilerOptions options, int stringTypeId, ProgramNumbers numbers, ImmutableArray<GivenStaticConstructor> staticConstructors);
}
