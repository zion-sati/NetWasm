// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedMethodCollector
{
    // The methods an edit writes the code of, analyzed: those edited that the program has, and those they call that it
    // lacks, with what these call in turn; or why the edit does more than write methods. A method nothing calls yet waits for
    // the edit that does.
    CutoffFinding<WrittenMethods> Collect(EarlyCutoffRequest request, KeptCompilation kept, IReadOnlyCollection<EntityKey> edited,
        ProgramMetadataServices metadata);
}
