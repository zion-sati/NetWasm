// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

// What limits a method's field load reuse: the offsets that start blocks and the offsets in filters, which take no
// part, the locals and arguments whose address the method takes, and the fields whose address it takes.
internal sealed record FieldLoadScan(
    HashSet<int> BlockStarts,
    HashSet<int> FilterOffsets,
    IReadOnlySet<Slot> ExposedSlots,
    HashSet<EntityKey> AddressedFields);

// A field read that can take part: the field as reuse tracks it, and the type the read finds.
internal sealed record FieldLoadRead(FieldLoadKey Key, CliTypeIdentity Type);
