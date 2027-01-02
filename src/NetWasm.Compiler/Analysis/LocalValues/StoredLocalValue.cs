// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.LocalValues;

// A store of a constant, or of another local's value plus one: Source is that local, or null, and the instructions from
// First up to the store, which do nothing else, push the value.
internal readonly record struct StoredLocalValue(int? Source, int Offset, int First);
