// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// Protected blocks that start where an enclosing one does but hold fewer of its awaits: they start at a label of their
// own, and are a point of the dispatch where they hold an await. Regions are their indexes among the body's.
internal sealed record RuntimeAsyncProtectedRun(RuntimeAsyncPoint? Point, CilBodyLabel Start, ImmutableArray<int> Regions);
