// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// What a constructor leaves in a field: one of its arguments, numbered from zero without the object, or a constant.
internal sealed record ConstructorFieldStore(EntityKey Field, CliTypeIdentity Type, int? Argument, CilInstruction? Constant);
