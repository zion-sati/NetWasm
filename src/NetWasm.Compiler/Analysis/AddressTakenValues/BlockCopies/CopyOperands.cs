// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

// A block copy's operands, traced to two locals and a length, with the instructions that carried them.
internal sealed record CopyOperands(int Destination, int Source, CopyLength Length, List<int> Chain);
