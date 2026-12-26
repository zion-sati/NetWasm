// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal interface IKeptProgramReaderFactory
{
    KeptProgramReader Create(ImmutableArray<ReadOnlyMemory<byte>> pieces, ProgramMetadataServices metadata);
}
