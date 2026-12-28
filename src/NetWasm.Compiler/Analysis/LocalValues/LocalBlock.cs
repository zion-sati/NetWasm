// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// A block's instructions without nops, and what each local holds ahead of them.
internal sealed record LocalBlock(ImmutableArray<CilInstruction> Code, ImmutableArray<HeldValue> Held);
