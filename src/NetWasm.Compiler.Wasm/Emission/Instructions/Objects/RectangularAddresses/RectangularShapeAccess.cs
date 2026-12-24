// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

// Where a multi-dimensional access reads the array's lower bounds, lengths and data: the shape layout in memory, or the
// locals a method's loops snapshot them in.
internal sealed record RectangularShapeAccess(RectangularArrayLayout Shape, RectangularArraySnapshotLocals? Snapshot);
