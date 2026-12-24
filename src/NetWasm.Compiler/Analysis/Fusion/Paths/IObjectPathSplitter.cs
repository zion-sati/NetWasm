// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IObjectPathSplitter
{
    // The body where the first new object that meets another value goes on alone, over a copy of the instructions that use
    // it; the body itself when none does within bounds.
    CilMethodBody Split(CilMethodBody body);
}
