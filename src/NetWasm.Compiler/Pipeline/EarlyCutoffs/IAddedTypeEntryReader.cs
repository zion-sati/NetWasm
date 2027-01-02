// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedTypeEntryReader
{
    // What the type table says of a type an edit adds that has no interfaces of its own. The numbers are those of the running
    // program with those of the edit's own types.
    CutoffFinding<RuntimeTypeTableEntry> Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers);
}
