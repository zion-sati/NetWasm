// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface ICodeLabelResolver
{
    // The written code with an offset for each instruction, and each branch to where its label starts.
    ImmutableArray<CilInstruction> Resolve(LabeledCode code);
}
