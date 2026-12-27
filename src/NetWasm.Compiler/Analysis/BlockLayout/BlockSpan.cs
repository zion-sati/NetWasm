// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.BlockLayout;

// Blocks that keep their places next to each other, by their first and last.
internal sealed record BlockSpan(int First, int Last);
