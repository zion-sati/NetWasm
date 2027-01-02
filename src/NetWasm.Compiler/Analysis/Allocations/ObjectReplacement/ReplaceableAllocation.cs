// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A newobj stored straight into a local by the instruction after it, whose constructor only sets the object's fields.
internal sealed record ReplaceableAllocation(int Index, int Local, CliTypeIdentity Type, MethodInstanceModel Constructor,
    ImmutableArray<ConstructorFieldStore> Stores);
