// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IKeptSymbolNamer
{
    // The kept compile's symbols named by the request's sources, or why they cannot be.
    CutoffFinding<KeptSymbolNames> Name(EarlyCutoffRequest request, KeptCompilation kept, IMethodRepository methods,
        ISymbolFormatter symbols, IReadOnlyCollection<EntityKey> edited, WrittenMethods written);
}
