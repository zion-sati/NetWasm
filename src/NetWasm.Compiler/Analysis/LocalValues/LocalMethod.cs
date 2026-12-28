// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// A method, the locals that change or are read where no store or load shows it (those whose address is taken, the pinned ones,
// and those a handler stores: a finally runs between a leave and where it goes), and the others that hold a whole int.
internal sealed record LocalMethod(CilMethodBody Body, IReadOnlySet<int> Hidden, IReadOnlySet<int> Ints);
