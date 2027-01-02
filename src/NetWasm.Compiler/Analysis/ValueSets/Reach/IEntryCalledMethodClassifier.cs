// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IEntryCalledMethodClassifier
{
    // Whether the program's generated entry calls the method before the program's own code, which no IL shows.
    bool Classify(MethodDefinitionModel method);
}
