// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedMethodPatcher
{
    // The edited methods' code for the last compile's module, or why only a full compile gives it.
    CutoffFinding<EditedMethodPatch> Patch(EarlyCutoffRequest request, KeptCompilation kept, EarlyCutoffStackTraces? stackTraces,
        IReadOnlyCollection<EntityKey> edited, ProgramMetadataServices metadata);
}
