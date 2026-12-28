// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendableStaticFieldClassifier
{
    // Whether a static field the program never read or wrote needs nothing but storage of its own.
    bool IsAppendable(FieldDefinitionModel field, UnitProgramFacts program, ProgramMetadataServices metadata);
}
