// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A loop body's conditions as statements without a condition: the operands of each comparison, subtracted, are added to a local
// of its own that the method does not have, one of Locals. What each compares is in Comparisons, and every iteration makes the
// first Always of them.
internal sealed record GuardStatements(List<CilInstruction> Statements, IReadOnlyList<GuardComparison> Comparisons, IReadOnlyList<int> Locals, int Always);
