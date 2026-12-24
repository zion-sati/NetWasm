// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

// What a loop body that writes only temporaries and blocks does: the locals its block writes write and read, and the
// instructions that take the addresses they do it through.
internal sealed record BlockWriteEffects(
    IReadOnlySet<int> Destinations,
    IReadOnlySet<int> Sources,
    IReadOnlySet<int> Addresses);
