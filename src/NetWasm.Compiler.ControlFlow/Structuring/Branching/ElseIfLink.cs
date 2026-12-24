// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// One condition of an else-if chain: its block, its arm that is a closed region (and whether that region reaches the
// join), which arm continues the chain, and the start of the continuing arm.
internal sealed record ElseIfLink(BasicBlock Block, int BodyStart, bool BodyReachesJoin, bool ContinuesWhenTrue, int Continuation);
