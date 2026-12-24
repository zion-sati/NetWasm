// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A unit's queries are the ones its own body asks, whichever methods its worker emitted before it. Value-type Equals
// and GetHashCode and enum ToString call core library methods; finding them is no query of the program, so no unit
// records the whole program's type descriptors for them, and a body records the same queries as its twin.
public sealed class UnitQueryDeterminismTests
{
    private const string Source = """
        public enum Shade { Light, Dark }

        public struct Pair
        {
            public int Number;
            public object Item;
        }

        public static class EntryPoint
        {
            public static int Run(int input) => First(input) + Second(input);

            public static int First(int input)
            {
                var left = new Pair { Number = input, Item = "a" };
                var right = new Pair { Number = input, Item = "a" };
                var shade = input > 0 ? Shade.Dark : Shade.Light;
                return (left.Equals(right) ? 1 : 0) + left.GetHashCode() + shade.ToString().Length;
            }

            public static int Second(int input)
            {
                var left = new Pair { Number = input, Item = "a" };
                var right = new Pair { Number = input, Item = "a" };
                var shade = input > 0 ? Shade.Dark : Shade.Light;
                return (left.Equals(right) ? 1 : 0) + left.GetHashCode() + shade.ToString().Length;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TwinBodiesRecordTheSameQueries(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        const string Name = "twins";
        var memory = new UnitStoreMemory();
        var options = new CompilerOptions(assets.CompileSource("UnitTwins", Source), [assets.CoreLib], "EntryPoint",
            "Run", [], Target: target, Optimization: FinalWasmOptimization.O0)
        {
            IntermediateOutputPath = Name,
            CompiledUnits = true,
        };
        using var provider = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        provider.GetRequiredService<INetWasmCompiler>().Compile(options);

        using var store = new MemoryUnitStoreLoader(memory).Load(Name);
        // A unit is named by its method's token; the compiler numbers methods in declaration order: Run, First, Second.
        var first = Queries(store, "[UnitTwins]EntryPoint::0x06000002");
        var second = Queries(store, "[UnitTwins]EntryPoint::0x06000003");

        // Whichever method a worker emitted first held the table, so any unit may be the one.
        var holders = Holders(store, UnitQueryKind.TypeDescriptors);
        Assert.True(holders.Length == 0, "units holding the type descriptors: " + string.Join(", ", holders));
        Assert.Equal(first, second);
    }

    // The identities of the live units that hold a query of the kind.
    private static ImmutableArray<string> Holders(UnitStore store, UnitQueryKind kind)
    {
        var holders = ImmutableArray.CreateBuilder<string>();
        foreach (var location in store.LiveUnits())
        {
            var segment = store.Segments[location.Segment]!;
            var record = segment.Record(location.Offset);
            for (var index = 0; index < record.QueryCount; index++)
            {
                if (segment.Query(record.QueryId(index)).Kind != kind) continue;
                holders.Add(record.Identity.ToString());
                break;
            }
        }
        return holders.ToImmutable();
    }

    // The queries of the unit, its own name in a key (its call sites, its stack trace id) made the same for every
    // unit, ordered so twins compare equal.
    private static ImmutableArray<(UnitQueryKind Kind, string Key)> Queries(UnitStore store, string identity)
    {
        var location = store.Find(identity);
        Assert.True(location is not null, $"no unit {identity}");
        var segment = store.Segments[location.Value.Segment]!;
        var record = segment.Record(location.Value.Offset);
        // [Assembly]Type::token names the method in call site keys, Assembly:token in its stack trace id.
        var token = identity[(identity.IndexOf("::", StringComparison.Ordinal) + 2)..];
        var definition = identity[1..identity.IndexOf(']')] + ":" + token;
        var queries = new List<(UnitQueryKind Kind, string Key)>(record.QueryCount);
        for (var index = 0; index < record.QueryCount; index++)
        {
            var query = segment.Query(record.QueryId(index));
            queries.Add((query.Kind, query.Key.ToString().Replace(identity, "<self>", StringComparison.Ordinal)
                .Replace(definition, "<self>", StringComparison.Ordinal)));
        }
        Assert.NotEmpty(queries);
        return [.. queries.OrderBy(static query => query.Kind).ThenBy(static query => query.Key, StringComparer.Ordinal)];
    }
}
