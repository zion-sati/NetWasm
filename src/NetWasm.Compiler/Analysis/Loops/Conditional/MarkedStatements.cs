// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Statements in which each addition is a plain one of the value itself, and what those of each local really do.
internal sealed record MarkedStatements(List<CilInstruction> Statements, Dictionary<int, MarkedAddition> Additions);
