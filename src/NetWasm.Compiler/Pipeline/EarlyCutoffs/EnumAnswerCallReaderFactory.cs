// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EnumAnswerCallReaderFactory(IInPlaceAnswerCallReaderFactory others, IEnumAnswerReader answers, ITypeFinderFactory finders) : IInPlaceAnswerCallReaderFactory
{
    private readonly IInPlaceAnswerCallReaderFactory _others = others ?? throw new ArgumentNullException(nameof(others));
    private readonly IEnumAnswerReader _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));

    public IInPlaceAnswerCallReader Create(MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        return new EnumAnswerCallReader(_answers, metadata.Intrinsics, new IntrinsicHelperResolver(_finders.Create(program), metadata.Methods), _others.Create(program, metadata));
    }
}
