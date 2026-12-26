// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A store to a local that holds the objects: of the object an allocation, by number, just made, or a copy of another local.
internal readonly record struct ObjectStore(int Local, int? Allocation, int Source);
