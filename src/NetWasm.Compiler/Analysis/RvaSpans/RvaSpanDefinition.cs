// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

// A span local's one store (Store) of the span read from RVA data (Producer), by instruction index.
internal sealed record RvaSpanDefinition(int Producer, int Store, CilOperand.ReadOnlySpanData View);
