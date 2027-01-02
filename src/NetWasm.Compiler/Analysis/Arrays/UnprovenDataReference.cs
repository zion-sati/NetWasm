// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays;

// A data reference taken before a loop that a null array would make throw where the loop itself would not: its offset in
// the rewritten body, and the index in the original body of the array load of the first access that reads through it.
internal sealed record UnprovenDataReference(int Offset, int Access);
