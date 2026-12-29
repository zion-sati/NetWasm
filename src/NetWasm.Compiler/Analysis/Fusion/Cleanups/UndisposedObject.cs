// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// A store of an object to a local, and the loads of the local that find that object and no other.
internal sealed record UndisposedObject(int Local, int Store, ImmutableArray<int> Loads);
