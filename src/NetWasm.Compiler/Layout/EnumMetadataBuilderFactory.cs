// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout;

internal sealed class EnumMetadataBuilderFactory : IEnumMetadataBuilderFactory
{
    public IEnumMetadataBuilder Create(ManagedStaticDataBuildState state, IStaticDataAllocator allocator, WasmTargetLayout target)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(allocator);
        ArgumentNullException.ThrowIfNull(target);
        return new EnumMetadataBuilder(state, new EnumUnderlyingTypeCodeReader(), new EnumMemberLayouter(state), new EnumRuntimeDescriptorWriter(state, allocator, target));
    }
}
