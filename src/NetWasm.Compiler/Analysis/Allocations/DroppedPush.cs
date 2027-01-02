// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations;

// A push whose value the pop at an index drops, and how many values the push took that must be popped in its place.
internal readonly record struct DroppedPush(int Pop, int Taken);
