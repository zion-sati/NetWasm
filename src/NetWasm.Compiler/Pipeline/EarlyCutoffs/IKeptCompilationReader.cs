// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IKeptCompilationReader
{
    // The compile kept beside the request's inputs, or why it cannot serve the request.
    CutoffFinding<KeptCompilation> Read(EarlyCutoffRequest request, IMethodRepository methods, IFieldRepository fields);
}
