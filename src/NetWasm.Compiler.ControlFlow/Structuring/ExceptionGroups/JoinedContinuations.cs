// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A group's continuations, and the block the code after the group goes on at when they meet at one; without it the first
// continuation's code follows the group.
internal sealed record JoinedContinuations(ContinuationTarget[] Targets, int? Join);
