// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IMissingProgramItemFinder
{
    // Why the edited methods need more than the last full compile's program has, or null when it has all they add.
    string? Find(EditedMethods edited, IReadOnlySet<InputFingerprint> items, UnitProgramFacts program,
        ProgramMetadataServices metadata);
}
