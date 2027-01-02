// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Tests.Analysis;

internal sealed class NoTypeFieldInitializers : ITypeFieldInitializerReader
{
    public IEnumerable<string> Read(ReachableMethodAnalysis analysis) => [];
}
