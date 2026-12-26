// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Diagnostics;

internal sealed class CompilerLayoutSnapshotBuilder : ICompilerLayoutSnapshotBuilder
{
    public CompilerLayoutsArtifact BuildLayouts(ManagedLayoutSnapshot layouts)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        return new CompilerLayoutsArtifact(
            layouts.Target.Target,
            layouts.Target.AddressSize,
            layouts.Target.ObjectReferenceSize,
            layouts.StaticDataEnd,
            [.. layouts.StaticRootAddresses.Order()],
            [.. layouts.TypeDescriptors.OrderBy(value => value.TypeId.Value)],
            [.. layouts.ConstructedTypeDescriptors.OrderBy(value => value.TypeId.Value)],
            [.. layouts.ValueTypeDescriptors.OrderBy(value => value.TypeId.Value)],
            [.. layouts.DataSegments.OrderBy(value => value.Address)
                .Select(value => new CompilerDataSegmentArtifact(value.Address, value.Data.Length))]);
    }
}
