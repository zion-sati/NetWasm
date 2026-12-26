// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

// The program's entry calls the methods of one name.
internal sealed class EntryCalled(string? name = null) : IEntryCalledMethodClassifier
{
    public bool Classify(MethodDefinitionModel method) => method.Name == name;
}
