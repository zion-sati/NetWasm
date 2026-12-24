// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// What each parameter is known to hold (null where anything), a copy of it as the rewrite may rely on it, and the
// arguments the body stores to.
internal sealed record ReliedArguments(HashSet<ScalarConstant>?[] Values, HashSet<ScalarConstant>?[] Relied, HashSet<int> Stored);
