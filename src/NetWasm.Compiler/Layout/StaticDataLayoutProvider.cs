// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal sealed class StaticDataLayoutProvider(
    ManagedLayoutSnapshot snapshot) : IStaticDataLayout
{
    private readonly ManagedLayoutSnapshot _snapshot = snapshot ??
        throw new ArgumentNullException(nameof(snapshot));

    public int StaticDataEnd => _snapshot.StaticDataEnd;
    public int StaticRootTableAddress => _snapshot.StaticData.StaticRootTableAddress;
    public ImmutableArray<DataSegment> DataSegments => _snapshot.DataSegments;
    // No native code runs between the setup and an instance's first call, so the native stack is empty too.
    public ImmutableArray<MemoryRegion> SetupOnlyMemory =>
        [new(0, ManagedLayoutSnapshot.StaticDataStart), .. _snapshot.StaticData.SetupOnlyData];
    public int TypeTableAddress => _snapshot.StaticData.TypeTableAddress;
    public int TypeObjectTableAddress => _snapshot.StaticData.TypeObjectTableAddress;
    public int TypeObjectCacheAddress => _snapshot.StaticData.TypeObjectCacheAddress;
    public int TypeObjectCount => _snapshot.StaticData.TypeObjectCount;
    public int TypeObjectSize => _snapshot.StaticData.TypeObjectSize;
    public int StringLiteralsStart => _snapshot.StaticData.StringLiteralsStart;
    public int StringLiteralsEnd => _snapshot.StaticData.StringLiteralsEnd;
    public int SharedArrayTargetsAddress => _snapshot.StaticData.SharedArrayTargetsAddress;
    public int SharedArrayTargetCount => _snapshot.StaticData.SharedArrayTargetCount;

    public IEntryLookup<string, int> TypeObjectAddresses { get; } = Lookups.Of(snapshot.StaticData.TypeObjects);

    public StringLayout GetStringLayout(string value) =>
        _snapshot.StaticData.Strings.TryGetValue(value, out var layout)
            ? layout
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                "string literal was not assigned static storage"));
}
