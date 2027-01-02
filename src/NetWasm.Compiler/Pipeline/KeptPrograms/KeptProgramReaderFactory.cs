// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramReaderFactory : IKeptProgramReaderFactory
{
    public KeptProgramReader Create(ImmutableArray<ReadOnlyMemory<byte>> pieces, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return new(new(default, new UnitPieceByteSource(pieces), new UnitNumberedStringReader(), metadata.Methods, metadata.Fields));
    }
}
