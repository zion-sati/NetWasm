// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

// One method name asks about the whole program.
internal sealed class ProgramFacts : IProgramFactQueries
{
    public const string Query = "Observed";

    public bool IsQuery(MethodDefinitionModel method) => method.Name == Query;
}
