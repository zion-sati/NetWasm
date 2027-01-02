// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// A loop whose rare blocks go behind it. The loads that lie ahead of its jump from Ahead on are Kept, which only the code ahead
// of the loop makes, and Loads, which each of its rare blocks makes again. After a rare block an iteration goes on at Rest.
internal sealed record RareBlockLoop(
    RoslynLoop Loop, int Ahead, ImmutableArray<LocalFieldLoad> Kept, ImmutableArray<LocalFieldLoad> Loads, ImmutableArray<RareBlock> Blocks, int Rest);
