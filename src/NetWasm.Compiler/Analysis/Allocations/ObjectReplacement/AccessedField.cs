// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// The field an instruction accesses, the type of its value there, and the type that declares it.
internal readonly record struct AccessedField(EntityKey Field, CliTypeIdentity Type, EntityKey Owner);
