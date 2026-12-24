// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface IInlinedBodyBuilder
{
    // The body with the written locals and instructions, renumbered, and its branches and exception regions where their
    // instructions landed.
    CilMethodBody Build(CilMethodBody body, InliningOutput output);
}
