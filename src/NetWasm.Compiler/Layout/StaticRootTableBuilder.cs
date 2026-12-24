// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// The static roots as the runtime reads them in place (register_static_roots): a count, then each root's address in
// ascending order, all of 32 bits at either address width, since static data lies below 2 GiB. It is the last static
// data, after every builder that adds a root. No two fields share an address, so a repeated one means that a builder
// placed a field over another or counted one twice.
internal sealed class StaticRootTableBuilder(ManagedStaticDataBuildState state) : IStaticRootTableBuilder
{
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public void Build()
    {
        if (_state.StaticRoots.Count == 0)
        {
            return;
        }
        _state.StaticRootAddresses = [.. _state.StaticRoots.Order()];
        var roots = _state.StaticRootAddresses;
        var bytes = new byte[checked((roots.Length + 1) * sizeof(int))];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, roots.Length);
        for (var index = 0; index < roots.Length; index++)
        {
            if (index != 0 && roots[index] == roots[index - 1])
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.RuntimeContract, $"static root {roots[index]} was added twice"));
            }
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((index + 1) * sizeof(int)), roots[index]);
        }
        _state.Cursor = ManagedTypeLayoutCompiler.Align(_state.Cursor, sizeof(int));
        _state.StaticRootTableAddress = _state.Cursor;
        _state.Segments.Add(new DataSegment(_state.Cursor, [.. bytes]));
        _state.Cursor += bytes.Length;
    }
}
