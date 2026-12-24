// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A value an instruction stores, passes or returns, by its depth from the top of the instruction's entry stack (1 for
// the top), with the type declared for it.
internal readonly record struct StoredValue(int FromTop, CliTypeIdentity Type);
