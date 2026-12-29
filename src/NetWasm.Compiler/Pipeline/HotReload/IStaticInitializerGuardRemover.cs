// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IStaticInitializerGuardRemover
{
    // The numbers without the marks that the static constructors ran which the edit gives classes that have none, and without the
    // functions that check them.
    ProgramNumbers Remove(ProgramNumbers numbers, CompilationInputObservation inputs, ProgramMetadataServices metadata);
}
