// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedByRefEffectsReader
{
    // What callers assume each method an edit adds does with the addresses it is given, by name.
    ImmutableDictionary<string, ManagedByRefMethodEffects> Read(WrittenMethods written, UnitProgramFacts program, ProgramMetadataServices metadata);
}
