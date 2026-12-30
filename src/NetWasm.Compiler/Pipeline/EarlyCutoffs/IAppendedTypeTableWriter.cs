// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedTypeTableWriter
{
    // The bytes of the running program's type table that change: for the types, and for those that the request says are gone or are
    // back. The numbers of the kept compilation are those of the running program with those of the types.
    CutoffFinding<DataSegment[]> Write(ImmutableArray<AddedType> types, KeptCompilation kept, EarlyCutoffRequest request);
}
