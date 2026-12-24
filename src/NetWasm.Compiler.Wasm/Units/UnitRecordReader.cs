// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Reads a unit's record as a managed value, for compaction and tests; restoring never needs it.</summary>
internal static class UnitRecordReader
{
    internal static CompiledUnit Read(UnitRecord record)
    {
        var parameters = ImmutableArray.CreateBuilder<NetWasm.Compiler.Core.CliValueKind>(record.ParameterCount);
        for (var index = 0; index < record.ParameterCount; index++) parameters.Add(record.Parameter(index));
        var moreResults = ImmutableArray.CreateBuilder<NetWasm.Compiler.Core.CliValueKind>(record.MoreResultCount);
        for (var index = 0; index < record.MoreResultCount; index++) moreResults.Add(record.MoreResult(index));
        var relocations = ImmutableArray.CreateBuilder<UnitRelocation>(record.RelocationCount);
        for (var index = 0; index < record.RelocationCount; index++)
        {
            var relocation = record.Relocation(index);
            relocations.Add(new(relocation.Offset, relocation.Length, relocation.Space,
                record.RelocationSymbol(index).ToString(), relocation.IsSigned33));
        }
        var blocks = ImmutableDictionary.CreateBuilder<int, int>();
        for (var index = 0; index < record.BlockCount; index++)
        {
            var (block, count) = record.Block(index);
            blocks[block] = count;
        }
        return new(record.Identity.ToString(), record.Input, record.Dependencies(), [.. record.Body],
            relocations.MoveToImmutable(), record.InstructionCount)
        {
            FunctionName = record.FunctionName.ToString(),
            Parameters = parameters.MoveToImmutable(),
            Result = record.Result,
            MoreResults = moreResults.MoveToImmutable(),
            IsAggressiveInlining = record.IsAggressiveInlining,
            IsNoInlining = record.IsNoInlining,
            EnvironmentKey = record.EnvironmentKey.ToString(),
            BlockEmissionCounts = blocks.ToImmutable(),
            ExceptionGroups = record.HasExceptionGroups ? record.ExceptionGroups() : null,
            RootMap = record.HasRootMap ? [.. record.RootMapBytes] : null,
            RootMapDependencies = record.RootMapDependencies(),
            CallSites = record.CallSites(),
        };
    }
}
