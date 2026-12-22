// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.LeaveChains;

// Every protected block and handler of a body as a scope, sorted outer first, with the innermost scope around each (-1
// for none) and its depth.
internal sealed record ExceptionScopes(ScopeRange[] Ranges, int[] Parents, int[] Depths);
