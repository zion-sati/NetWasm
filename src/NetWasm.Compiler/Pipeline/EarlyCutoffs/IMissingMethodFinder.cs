// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IMissingMethodFinder
{
    // The methods these may run that the program has no function for and can be given one.
    ImmutableArray<WrittenMethod> Find(EditedMethods callers, UnitProgramFacts program,
        IReadOnlySet<InputFingerprint> items, ProgramMetadataServices metadata);
}
