// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// The blocks that a loop or a dispatcher repeats, without those of the repeated code inside it, and the position of the
// repeated code around it: -1 where nothing repeats it.
internal sealed record RepeatedCode(int Enclosing, IReadOnlySet<StructuredBlockId> Blocks);
