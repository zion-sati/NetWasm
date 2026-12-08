// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The islands sample's C# (samples/code-splitting-islands/Islands), cut as the sample's build cuts it: one piece per
// island, the state and the libraries two islands share left once in the main module, and results that match the
// program built without splitting (docs/code-splitting.md, "Islands that share one base").
public sealed class CodeSplittingIslandsTests(ITestOutputHelper output)
{
    private const string EntrySource = """
        using System;
        using System.Threading.Tasks;
        using NetWasm.Splitting;

        public static class EntryPoint
        {
            private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

            private static int Hash(string text, int hash)
            {
                foreach (var c in text) hash = unchecked((hash ^ c) * 16777619);
                return hash;
            }

            public static int Run(int input)
            {
                var score = 0;
                var hash = unchecked((int)2166136261);
                var table = Wait(LazyModule.LoadAsync("island-table", () => TableIsland.Mount("island-table")));
                if (table.Contains("All products", StringComparison.Ordinal)) score |= 1;
                var search = Wait(LazyModule.LoadAsync("island-search", () => SearchIsland.Mount("island-search")));
                var results = Wait(LazyModule.LoadAsync("island-search", () => SearchIsland.Search("steel")));
                // The search island set the filter; the table island reads it, with no value passed between them.
                var filtered = Wait(LazyModule.LoadAsync("island-table", () => TableIsland.Render()));
                if (FilterState.Text == "steel" &&
                    filtered.Contains("Products matching “steel”", StringComparison.Ordinal))
                {
                    score |= 2;
                }
                var form = Wait(LazyModule.LoadAsync("island-form", () => FormIsland.Mount("island-form")));
                var order = Wait(LazyModule.LoadAsync("island-form",
                    () => FormIsland.Submit("Ada@Example.com", "12", "1")));
                if (order.StartsWith("Ordered 1", StringComparison.Ordinal)) score |= 4;
                var refused = Wait(LazyModule.LoadAsync("island-form", () => FormIsland.Submit("ada", "999", "0")));
                if (refused.Contains("not valid", StringComparison.Ordinal) &&
                    refused.Contains("no product", StringComparison.Ordinal))
                {
                    score |= 8;
                }
                foreach (var text in new[] { table, search, results, filtered, form, order, refused })
                    hash = Hash(text, hash);
                return score * 100_000_000 + (hash & 0x3ffffff) % 100_000_000;
            }
        }
        """;

    // One island as a program of its own, as samples/code-splitting-islands/separate builds it.
    private static string SeparateEntrySource(string island) =>
        "public static class EntryPoint { public static int Run(int input) => (" + island switch
        {
            "Table" => "TableIsland.Mount(\"island-table\") + TableIsland.Render()",
            "Search" => "SearchIsland.Mount(\"island-search\") + SearchIsland.Search(\"steel\")",
            _ => "FormIsland.Mount(\"island-form\") + FormIsland.Submit(\"ada@example.com\", \"12\", \"1\")",
        } + ").Length; }";

    private static CompilationResult Compile(TestAssets assets, string name, bool split,
        FinalWasmOptimization optimization, string entrySource = EntrySource, string[]? islandFiles = null)
    {
        // CompileOptimizedSourceFiles takes each file's text, which it writes out itself.
        var islands = Path.Combine(assets.Root, "samples", "code-splitting-islands", "Islands");
        string[] sources =
        [
            entrySource,
            .. (islandFiles ?? ["Catalog.cs", "TableIsland.cs", "SearchIsland.cs", "FormIsland.cs"])
                .Select(file => File.ReadAllText(Path.Combine(islands, file))),
        ];
        var assembly = assets.CompileOptimizedSourceFiles(name, sources);
        // The islands build as the sample's JavaScript module does: against the platform world, with the JavaScript
        // export boundary. The form island's Regex reads the clock (Environment.TickCount), which only a selected world
        // provides; the oracle answers the world's clock imports.
        return NetWasmCompiler.Compile(
            CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run") with
            {
                Optimization = optimization,
                UseJavaScriptExportBoundary = true,
                CodeSplitting = split,
            });
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void EachIslandIsAPieceAndTheIslandsShareTheMainModule(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var whole = Compile(assets, "IslandsWhole", split: false, optimization);
        var split = Compile(assets, "IslandsSplit", split: true, optimization);
        Assert.Equal(["island-form", "island-search", "island-table"], split.Pieces.Select(piece => piece.Name));
        if (optimization == FinalWasmOptimization.O0)
        {
            var table = split.Pieces.Single(piece => piece.Name == "island-table").Methods;
            var search = split.Pieces.Single(piece => piece.Name == "island-search").Methods;
            var form = split.Pieces.Single(piece => piece.Name == "island-form").Methods;
            Assert.Contains(table, method => method.Contains("TableIsland::Render", StringComparison.Ordinal));
            Assert.Contains(search, method => method.Contains("SearchIsland::Search", StringComparison.Ordinal));
            Assert.Contains(form, method => method.Contains("FormIsland::Submit", StringComparison.Ordinal));
            Assert.Contains(form, method => method.Contains("Regex", StringComparison.Ordinal));
            // What two islands use is the main module's, once: the catalog, the shared filter's test, and LINQ's
            // Where, which the table and the search both call.
            var moved = split.Pieces.SelectMany(piece => piece.Methods).ToArray();
            Assert.DoesNotContain(moved, method => method.Contains("Catalog::", StringComparison.Ordinal));
            Assert.DoesNotContain(moved, method => method.Contains("FilterState::Matches", StringComparison.Ordinal));
            Assert.DoesNotContain(moved, method => method.Contains("Enumerable::Where", StringComparison.Ordinal));
        }
        var expected = CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32, whole.StaticDataEnd);
        Assert.Equal(15, expected / 100_000_000);
        Assert.Equal(expected, CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [.. split.Pieces.Select(piece => piece.Module)], assets.Directory, 1,
            WasmTarget.Wasm32, split.StaticDataEnd));
        Assert.True(split.ApplicationModule.Length < whole.ApplicationModule.Length,
            $"{split.ApplicationModule.Length} >= {whole.ApplicationModule.Length}");
    }

    // What sharing one base saves, in the compiler's own output (the managed module, before the raw link adds the C
    // runtime and wasm-opt runs): three islands built separately each carry the base, CoreLib and the libraries they
    // use; as pieces of one build they carry it once.
    [Fact]
    public void IslandsBuiltSeparatelyEachCarryTheBase()
    {
        using var assets = TestAssets.Create();
        var split = Compile(assets, "IslandsShared", split: true, FinalWasmOptimization.O2);
        var shared = split.ApplicationModule.Length + split.Pieces.Sum(piece => piece.Module.Length);
        var separate = new Dictionary<string, int>();
        foreach (var island in new[] { "Table", "Search", "Form" })
        {
            var alone = Compile(assets, "Island" + island, split: false, FinalWasmOptimization.O2,
                SeparateEntrySource(island), ["Catalog.cs", island + "Island.cs"]);
            separate[island] = alone.ApplicationModule.Length;
        }
        output.WriteLine($"one build: main {split.ApplicationModule.Length} bytes, " + string.Join(", ",
            split.Pieces.Select(piece => $"{piece.Name} {piece.Module.Length}")) + $"; total {shared}");
        output.WriteLine("separate builds: " + string.Join(", ", separate.Select(pair => $"{pair.Key} {pair.Value}")) +
            $"; total {separate.Values.Sum()}");
        Assert.True(shared < separate.Values.Sum(), $"{shared} >= {separate.Values.Sum()}");
    }
}
