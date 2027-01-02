// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.ArrayStores;

// The types of the program's objects, besides the element type itself, that an array of the element type holds.
public sealed record ArrayStoreTest(CliTypeIdentity ElementType, ImmutableArray<CliTypeIdentity> StoredTypes);
