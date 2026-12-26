// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitRecordReader(IUnitCodeRenumberer renumberer, IUnitBodyRewriter rewriter) : IUnitRecordReader
{
    private readonly IUnitCodeRenumberer _renumberer = renumberer ?? throw new ArgumentNullException(nameof(renumberer));
    private readonly IUnitBodyRewriter _rewriter = rewriter ?? throw new ArgumentNullException(nameof(rewriter));

    public CompiledUnit Read(UnitSegment segment, UnitRecord unit)
    {
        ArgumentNullException.ThrowIfNull(segment);
        var written = AsWritten(unit);
        if (!segment.Numbers.HasMoved) return written;
        // A kept unit was restored in this compile, with these numbers.
        var renumbered = _renumberer.Renumber(segment, unit);
        if (renumbered.Numbers is not { } numbers)
            throw new InvalidOperationException($"The compiled unit of {written.Identity} was kept but cannot be renumbered: {renumbered.Failure}.");
        var body = _rewriter.Rewrite(unit.Body, [.. numbers.Places.Select(UnitBodyEdit.Of)]);
        var places = ImmutableArray.CreateBuilder<UnitNumberPlace>(numbers.Places.Length);
        for (var index = 0; index < numbers.Places.Length; index++)
            places.Add(new(body.Places[index].Offset, body.Places[index].Length, numbers.Places[index].Constant));
        return written with
        {
            Body = ImmutableCollectionsMarshal.AsImmutableArray(body.Body),
            Relocations = Shifted(written.Relocations, numbers.Places, body.Places),
            Numbers = numbers with { Places = places.MoveToImmutable() },
        };
    }

    // The relocations after numbers of the body took more or fewer bytes; both are in the body's order.
    private static ImmutableArray<UnitRelocation> Shifted(ImmutableArray<UnitRelocation> relocations, ImmutableArray<UnitNumberPlace> before,
        ImmutableArray<(int Offset, int Length)> after)
    {
        var shifted = ImmutableArray.CreateBuilder<UnitRelocation>(relocations.Length);
        var (shift, passed) = (0, 0);
        foreach (var relocation in relocations)
        {
            for (; passed < before.Length && before[passed].Offset < relocation.Offset; passed++)
                shift = after[passed].Offset + after[passed].Length - before[passed].Offset - before[passed].Length;
            shifted.Add(relocation with { Offset = relocation.Offset + shift });
        }
        return shifted.MoveToImmutable();
    }

    private static CompiledUnit AsWritten(UnitRecord record)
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
            Numbers = record.Numbers,
        };
    }
}
