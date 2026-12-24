// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A method's rewritten body, and the values the rewrite relied on its callers passing, by parameter.
internal sealed record ConstantSpecialization(CilMethodBody Body, HashSet<ScalarConstant>?[] Relied);
