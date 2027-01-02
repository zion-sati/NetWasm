// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IPathEndFinder
{
    // The index after the last instruction of the shortest run from the first to the last one given that can be copied: no
    // later instruction branches back into it, and no protected region crosses its end. Null when there is none, or none
    // that ends by the limit.
    int? Find(CilMethodBody body, int first, int last, int limit);
}
