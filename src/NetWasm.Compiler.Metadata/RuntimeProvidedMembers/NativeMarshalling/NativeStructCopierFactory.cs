// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Lays a struct out natively for both pointer sizes, as NativeStructCopier copies it.
internal sealed class NativeStructCopierFactory(INativeStructLayoutPlanner layouts) : INativeStructCopierFactory
{
    private readonly INativeStructLayoutPlanner _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    // Whether a struct lays out natively, and whether it converts, does not depend on the pointer size; only its sizes
    // and offsets do.
    public INativeStructCopier? Create(CliTypeIdentity type, NativeScalarConversions conversions)
    {
        if (_layouts.Plan(type, pointerSize: 4) is not { Converts: true } narrow)
        {
            return null;
        }
        var wide = _layouts.Plan(type, pointerSize: 8)!;
        return new NativeStructCopier(type, narrow, wide, conversions, new NativeStructDelegateKeeper(type, narrow, conversions.Members),
            new NativeStructStringFreer(narrow, wide, conversions.Members));
    }
}
