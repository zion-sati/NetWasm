// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAnsweringMethodFinder
{
    // The methods that the rounds' calls and the answers run, and that neither the program nor what is written has.
    CutoffFinding<IReadOnlyCollection<WrittenMethod>> Find(IEnumerable<EditedMethods> rounds, ImmutableArray<AnsweredDeclaration> answers,
        IReadOnlySet<CompiledMethodKey> written, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata);
}
