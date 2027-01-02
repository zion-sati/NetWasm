// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout;

// The static roots as the runtime reads them in place (register_static_roots): a count, then each root's address in
// ascending order, all of 32 bits at either address width, since static data lies below 2 GiB. It is the last static
// data, after every builder that adds a root. No two fields share an address, so a repeated one means that a builder
// placed a field over another or counted one twice.
internal sealed class StaticRootTableBuilder(ManagedStaticDataBuildState state, IStaticDataAllocator allocator) : IStaticRootTableBuilder
{
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly IStaticDataAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

    public void Build()
    {
        // Code that still runs after an edit may read a static field the edit took away.
        _state.StaticRootAddresses = [.. _state.StaticRoots.Concat(_state.KeptStaticRoots.Except(_state.StaticRoots)).Order()];
        var roots = _state.StaticRootAddresses;
        // The runtime takes the count as the program starts, so the room edits fill counts from then on.
        _state.StaticRootCapacity = _state.KeptStaticRootCapacity is { } kept
            ? Math.Max(kept, roots.Length)
            : _state.SpareStaticRoots == 0 ? null : checked(roots.Length + _state.SpareStaticRoots);
        var count = _state.StaticRootCapacity ?? roots.Length;
        if (count == 0)
        {
            return;
        }
        // An entry with no root reads a reference that is always null, after the entries.
        var hasSpare = _state.StaticRootCapacity is not null;
        var bytes = new byte[checked((count + 1) * sizeof(int) + (hasSpare ? sizeof(long) : 0))];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, count);
        for (var index = 0; index < roots.Length; index++)
        {
            if (index != 0 && roots[index] == roots[index - 1])
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.RuntimeContract, $"static root {roots[index]} was added twice"));
            }
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((index + 1) * sizeof(int)), roots[index]);
        }
        _state.StaticRootTableAddress = _allocator.Allocate(new(StaticDataKind.StaticRootTable, ""), bytes.Length, sizeof(int));
        for (var index = roots.Length; index < count; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((index + 1) * sizeof(int)),
                _state.StaticRootTableAddress + bytes.Length - sizeof(long));
        }
        _state.Segments.Add(new DataSegment(_state.StaticRootTableAddress, [.. bytes]));
    }
}
