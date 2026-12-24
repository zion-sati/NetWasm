// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

// The instructions that run the loop's in-bounds iterations ahead of its entry jump and store the next index to the
// counter, with the test's bound and the index of the test's branch back, which code follows.
internal sealed record IdiomCall(List<CilInstruction> Instructions, CilInstruction[] End, int Branch);
