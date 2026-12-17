// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// What inlining has spent of a method's budget and the budget itself, in units of .NET's JIT's estimate of the time it
// takes to compile the method (ManagedInliningBudget in the compiler).
public readonly record struct InliningCost(long Time, long Budget);
