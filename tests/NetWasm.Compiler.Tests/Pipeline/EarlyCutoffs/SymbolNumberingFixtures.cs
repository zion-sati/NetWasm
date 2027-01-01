// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// A last compile of App's methods A and B and Lib's method L, with one instance of the generic method G, and the symbols it
// gave their lines.
internal static class SymbolNumberingFixtures
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly AssemblyIdentity Lib = new("Lib");

    public static readonly EntityKey A = new(App, 0x06000001);
    public static readonly EntityKey B = new(App, 0x06000002);
    public static readonly EntityKey L = new(Lib, 0x06000001);
    public static readonly EntityKey Generic = new(App, 0x06000004);

    // Methods an edit adds.
    public static readonly EntityKey New = new(App, 0x06000009);
    public static readonly EntityKey Hidden = new(App, 0x0600000A);

    // Runtime-async methods, with the methods that are their bodies.
    public static readonly ImmutableDictionary<EntityKey, EntityKey> Waiting = ImmutableDictionary<EntityKey, EntityKey>.Empty
        .Add(new(App, 0x0600000B), New).Add(new(App, 0x0600000C), A).Add(new(App, 0x0600000D), Generic);

    // A method of the library an edit is the first to call.
    public static readonly EntityKey Called = new(Lib, 0x06000002);

    // A line of a.cs at each offset; 0 for none.
    public static ImmutableArray<WasmSourceLocation> Lines(params (int Offset, int Line)[] lines) =>
        [.. lines.Select(line => line.Line == 0 ? new WasmSourceLocation(line.Offset, null, 0) : new(line.Offset, "a.cs", line.Line))];

    public static ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> Sources(
        params (EntityKey Method, ImmutableArray<WasmSourceLocation> Lines)[] methods) =>
        methods.ToImmutableDictionary(method => method.Method, method => method.Lines);

    // The sources' debug files: one for each assembly, whose methods' lines only who asks for it has.
    public static IStackTraceSourceLocationReader Debugged(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources) =>
        EmissionFixtures.Fake<IStackTraceSourceLocationReader>((_, arguments) => arguments is [_, _, IReadOnlySet<string> assemblies]
            ? sources.Where(method => assemblies.Contains(method.Key.Assembly.Name)).ToImmutableDictionary()
            : sources);

    public static StackTraceSymbolTable Table(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources) =>
        StackTraceSymbolTable.Build([(A, "A"), (B, "B"), (L, "L")], [new("G<int>", Generic, "G")], sources);

    public static KeptCompilation Kept(StackTraceSymbolTable? table, PatchLedger? ledger = null, params int[] unasked)
    {
        var numbering = table is null ? null : new UnitStackTraces(new Dictionary<EntityKey, int> { [A] = 1, [B] = 2, [L] = 3 },
            new Dictionary<string, int> { ["G<int>"] = 4 }, new Dictionary<string, EntityKey> { ["G<int>"] = Generic },
            StackTraceSymbolTable.Fingerprint(table.Symbols, table.LocationSymbols));
        var answers = EditedMethodFixtures.Last([.. Enumerable.Range(1, 4).Except(unasked).Select(id =>
        {
            var symbols = default(ImmutableArray<StackTraceLocationSymbol>);
            var found = table?.LocationSymbols.TryGetValue(id, out symbols) == true;
            return (UnitQueryKind.StackTraceLocationSymbols, UnitTargetKeys.TracedMethod(Traced(id)), (object)new UnitLookup<ImmutableArray<StackTraceLocationSymbol>>(found, symbols));
        })]);
        return new(new([], [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, table is null ? null : Sidecar(table.Symbols))
        { PatchLedger = ledger }, new(null!, null!, null!) { StackTraces = numbering }, new(new(UnitStore.Empty), new(answers)), UnitFunctionIndices.Empty);
    }

    // The method with one of the last compile's symbols.
    public static TracedMethod Traced(int id) =>
        new(id switch { 1 => A, 2 => B, 3 => L, _ => Generic }, id == 4 ? "G<int>" : null, new(ProgramNumberKind.TracedMethod, id));

    // What the locations of the method with a symbol take.
    public static UnitLookup<ImmutableArray<StackTraceLocationSymbol>> LocationsOf(EarlyCutoffStackTraces numbered, int id) =>
        Assert.Single(numbered.EditedLocations, method => method.Key.Number.Value == id).Value;

    public static byte[] Sidecar(ImmutableArray<WasmStackTraceSymbol> symbols) => new SymbolSidecarWriter().Write(SymbolSidecarKind.Method,
        new string('b', SymbolSidecarWriter.BuildIdLength), [.. symbols.Select(symbol => new SymbolSidecarEntry(symbol.Id, [symbol.Name]))]).Bytes;

    public static CutoffFinding<EarlyCutoffStackTraces> Number(ISymbolNumberer numberer, SymbolNumberingRequest request) =>
        numberer.Number(request, new Methods(), new Names());

    public static SymbolNumberingRequest Request(KeptCompilation kept, params EntityKey[] edited) =>
        new(kept, EmissionFixtures.Snapshot, EmissionFixtures.Options, edited,
        new([new("App", AssemblyInputChange.BodiesChanged, []), new("Lib", AssemblyInputChange.Unchanged, [])], 0));

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, new EntityKey(key.Assembly, 0x02000001),
            key == A ? "A" : key == B ? "B" : key == New ? "New" : key == Called ? "Called" : key == Generic ? "G" : "L", true, MethodSignatureModel.Create(CliValueKind.Void), 0)
        { IsStackTraceHidden = key == Hidden, RuntimeAsyncBody = Waiting.TryGetValue(key, out var body) ? body : null };
    }

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
