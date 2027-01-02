// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A body whose code moved, and where each instruction that runs with the values it ran with before was and is now. One that a
// copy of its loop holds too is there twice, and one that went is not there.
internal sealed record MovedCode(CilMethodBody Body, ImmutableArray<(int Source, int Place)> Places);
