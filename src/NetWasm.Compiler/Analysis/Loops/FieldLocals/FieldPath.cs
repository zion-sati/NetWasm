// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Which part of a struct an address reaches: the fields from the struct inward, as the operands that name them. No
// fields: the whole struct.
internal readonly record struct FieldPath(ImmutableArray<CilOperand> Fields);
