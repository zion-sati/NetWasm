// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The loads that read what every caller passed to a parameter the body stores to, and the constants.
internal sealed record StoredParameterLoads(HashSet<int> Loads, ScalarConstant?[] Known);
