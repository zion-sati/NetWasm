// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncFrameRestoreEmitter : IRuntimeAsyncFrameRestoreEmitter
{
    // A slot that can hold a reference lets go of it, so a suspended frame keeps only what its suspension keeps.
    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, RuntimeAsyncFrameSlots frames, CilBodyLocal frame)
    {
        var slots = frames.Sites[site.Number - 1];
        var elements = new List<CilBodyElement>();
        for (var index = 0; index < site.Saved.Length; index++)
        {
            var saved = site.Saved[index];
            var path = frames.Paths[slots[index]];
            var slot = new CilOperand.FieldInstance(path[^1]);
            elements.AddRange([
                .. RuntimeAsyncFrameSlots.Owner(frame, path),
                Op(CilOperation.LoadField, slot),
                saved.Argument is { } argument
                    ? Op(CilOperation.StoreArgument, new CilOperand.Index(argument))
                    : Store(saved.Local!),
            ]);
            var type = path[^1].FieldType;
            if (!RuntimeAsyncTypes.HoldsReferences(type)) continue;
            elements.AddRange([
                .. RuntimeAsyncFrameSlots.Owner(frame, path),
                .. RuntimeAsyncTypes.IsReference(type)
                    ? [Op(CilOperation.LoadNull), Op(CilOperation.StoreField, slot)]
                    : new[] { Op(CilOperation.LoadFieldAddress, slot), Op(CilOperation.InitializeObject, new CilOperand.TypeIdentity(type)) },
            ]);
        }
        return [.. elements];
    }
}
