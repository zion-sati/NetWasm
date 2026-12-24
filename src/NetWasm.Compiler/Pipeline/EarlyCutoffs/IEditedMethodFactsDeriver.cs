// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedMethodFactsDeriver
{
    // The edited methods' facts, derived from the last compile's, or why a full compile might derive others.
    CutoffFinding<EditedMethodFacts> Derive(EarlyCutoffRequest request, UnitProgramFacts program,
        IReadOnlyCollection<EntityKey> edited, ProgramMetadataServices metadata);
}
