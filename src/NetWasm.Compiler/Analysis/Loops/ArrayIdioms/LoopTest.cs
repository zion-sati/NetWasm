// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

// A loop's test: the instructions that push its bound, and the index of its branch back to the body.
internal sealed record LoopTest(CilInstruction[] End, int Branch);
