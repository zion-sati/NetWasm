// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramPieces(UnitModelWriter models, IUnitWrittenPieces written) : IKeptProgramPieces
{
    private readonly UnitModelWriter _models = models ?? throw new ArgumentNullException(nameof(models));
    private readonly IUnitWrittenPieces _written = written ?? throw new ArgumentNullException(nameof(written));

    public KeptProgramWriter Writer { get; } = new(models, KeptModelComparers.ByReference);

    public ImmutableArray<ReadOnlyMemory<byte>> Finish()
    {
        _models.Finish();
        return [.. _written.Pieces];
    }
}
