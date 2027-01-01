// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// Stores of new objects of one class to a local, and the loads of the local that find one of those objects and nothing else.
internal sealed record UndisposedObject(int Local, ImmutableArray<int> Stores, ImmutableArray<int> Loads);
