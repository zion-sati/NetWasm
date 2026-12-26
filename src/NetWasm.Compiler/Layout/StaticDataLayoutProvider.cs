// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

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
    public ProgramNumber TypeTableAddress => new(ProgramNumberKind.TypeTable, _snapshot.StaticData.TypeTableAddress);
    public ImmutableArray<TypeObjectRun> TypeObjectRuns => _snapshot.StaticData.TypeObjectRuns;
    public ProgramNumber TypeObjectCacheAddress => new(ProgramNumberKind.TypeObjectCache, _snapshot.StaticData.TypeObjectCacheAddress);
    public ProgramNumber StringLiteralsStart => new(ProgramNumberKind.StringLiteralsStart, _snapshot.StaticData.StringLiteralsStart);
    public ProgramNumber StringLiteralsEnd => new(ProgramNumberKind.StringLiteralsEnd, _snapshot.StaticData.StringLiteralsEnd);
    public int SharedArrayTargetsAddress => _snapshot.StaticData.SharedArrayTargetsAddress;
    public int SharedArrayTargetCount => _snapshot.StaticData.SharedArrayTargetCount;

    public IEntryLookup<string, ProgramNumber> TypeObjectAddresses { get; } = Lookups.Of(
        snapshot.StaticData.TypeObjects.ToDictionary(static type => type.Key, static type => new ProgramNumber(ProgramNumberKind.TypeObject, type.Value),
            StringComparer.Ordinal));

    public StringLayout GetStringLayout(string value) =>
        _snapshot.StaticData.Strings.TryGetValue(value, out var layout)
            ? layout
            : throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                "string literal was not assigned static storage"));
}
