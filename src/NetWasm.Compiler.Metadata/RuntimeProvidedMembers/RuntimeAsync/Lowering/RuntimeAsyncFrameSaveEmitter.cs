// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncFrameSaveEmitter : IRuntimeAsyncFrameSaveEmitter
{
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, RuntimeAsyncFrameSlots frames, CilBodyLocal frame)
    {
        var slots = frames.Sites[site.Number - 1];
        var elements = new List<CilBodyElement>();
        for (var index = 0; index < site.Saved.Length; index++)
        {
            var saved = site.Saved[index];
            var path = frames.Paths[slots[index]];
            elements.AddRange([
                .. RuntimeAsyncFrameSlots.Owner(frame, path),
                saved.Argument is { } argument ? Argument(argument) : Load(saved.Local!),
                Op(CilOperation.StoreField, new CilOperand.FieldInstance(path[^1])),
            ]);
        }
        return [.. elements];
    }
}
