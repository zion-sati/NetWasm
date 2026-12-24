// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// Where a conditional branch goes when its condition holds and when it does not.
internal readonly record struct ConditionalArms(int WhenTrue, int WhenFalse);
