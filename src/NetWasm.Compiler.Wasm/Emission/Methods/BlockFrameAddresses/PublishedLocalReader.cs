// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

// A struct local whose address was taken stays a root at every safepoint the address may reach, also where the path taken never
// used the local. Such a safepoint reads the references through the local's frame address.
internal sealed class PublishedLocalReader : IPublishedLocalReader
{
    public IEnumerable<int> Read(StructuredBlockDefinition block, MethodRootMap roots)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(roots);
        var offsets = block.Instructions.Select(static instruction => instruction.Offset);
        if (block.Exit.GetOffset() is { } exit) offsets = offsets.Append(exit);
        return offsets
            .Select(offset => roots.Safepoints.GetValueOrDefault(offset))
            .OfType<SafepointRootMap>()
            .SelectMany(static point => point.Roots.Concat(point.ConstructorCallRoots))
            .Where(static source => source.Kind == RootSourceKind.Local)
            .Select(static source => source.Index);
    }
}
