// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

// A pure call of the loop whose arguments are invariant: the call's index, the first instruction of its arguments, and what it calls.
internal readonly record struct MovableCall(int First, int Call, MethodInstanceModel Target);
