// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.StateThreading;

// The cases of a method's lowered switches, by the offset each starts at.
internal sealed record SwitchCases(IReadOnlyDictionary<int, SwitchCase> ByOffset);
