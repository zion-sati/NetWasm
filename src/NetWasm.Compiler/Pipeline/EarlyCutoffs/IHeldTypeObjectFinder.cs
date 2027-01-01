// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IHeldTypeObjectFinder
{
    // The Type objects of the running program that the edited methods are the first to name, by their types' names.
    ImmutableDictionary<string, ProgramNumber> Find(EditedMethods analyzed, ProgramNumbers numbers, UnitAnswers last);
}
