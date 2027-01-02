// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Paths;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IQueryAttempts : IFusionAttempts
{
    // Whether each query had at least the room it has alone in every attempt made so far: what one could not fuse then, it
    // cannot fuse alone either.
    bool HadRoom { get; }

    // How many instructions the attempts made so far went through.
    long Walked { get; }
}
