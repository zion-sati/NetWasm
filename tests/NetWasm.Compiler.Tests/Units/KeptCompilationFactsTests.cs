// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Tests.Units;

// What a kept compile holds beside its module is read back as it was written.
public sealed class KeptCompilationFactsTests
{
    // The facts keep the result's sidecars, which a compile served from them writes again.
    [Fact]
    public void TheFactsKeepTheResultsSidecars()
    {
        var result = new ModuleCompilationResult([0x00, 0x61, 0x73, 0x6D], null!, 64);

        Assert.Null(KeptCompilationFacts.Of("options", result).TypeSymbols);
        var facts = KeptCompilationFacts.Of("options", result with
        {
            TypeSymbols = new(NetWasm.Compiler.Symbols.SymbolSidecarKind.Type, [1, 2]),
            MethodSymbols = new(NetWasm.Compiler.Symbols.SymbolSidecarKind.Method, [3]),
            SlottedFunctions = [4, 7],
        });
        Assert.Equal("options", facts.Options);
        Assert.Equal([1, 2], facts.TypeSymbols);
        Assert.Equal([3], facts.MethodSymbols);
        var read = Read(facts);
        Assert.Equal([1, 2], read.TypeSymbols);
        Assert.Equal([3], read.MethodSymbols);
        Assert.Equal([4, 7], read.SlottedFunctions);
        Assert.Empty(KeptCompilationFacts.Of("options", result).SlottedFunctions);
        Assert.Equal(64, KeptCompilationFacts.Of("options", result).StaticDataEnd);
    }

    // What edits added is all there or not read at all: a ledger that an older compiler wrote does not have everything that
    // this one looks at, and an entry that is missing must not pass for an empty one.
    [Fact]
    public void ALedgerThatLacksAnEntryIsNotRead()
    {
        var kept = KeptCompilationFacts.Of("options", new ModuleCompilationResult([], null!, 64) { PatchLedger = new(1, 2, 3, 4, 5) }).In(new([], [], [], []));
        var entries = typeof(PatchLedger).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(static entry => entry.CanWrite).Select(static entry => entry.Name).ToArray();

        Assert.NotNull(KeptCompilationFacts.Read(kept)!.PatchLedger);
        Assert.Contains(nameof(PatchLedger.StaticConstructors), entries);
        Assert.All(entries, entry =>
        {
            var facts = JsonNode.Parse(kept.Facts)!;
            Assert.True(facts[nameof(KeptCompilationFacts.PatchLedger)]!.AsObject().Remove(entry), entry);
            Assert.True(KeptCompilationFacts.Read(kept with { Facts = Encoding.UTF8.GetBytes(facts.ToJsonString()) }) is null, entry);
        });
    }

    // An added type may be made of others, so it is kept with all of them, and an instantiation's constructor with its arguments.
    [Fact]
    public void TheLedgerKeepsWhatEditsAddedByItsWholeName()
    {
        var app = new AssemblyIdentity("App");
        var added = CliTypeIdentity.Named(app, "Some", "Added", false);
        var list = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(app, "", "List`1", false), [CliTypeIdentity.SzArray(added)]);
        var constructor = new CompiledMethodKey(new(app, 0x06000003), "List<Added>..cctor");
        var ledger = new PatchLedger(1, 2, 3, 4, 5)
        {
            Types = [new(added, 7, []) { Definition = new(app, 0x02000005), IsAbstract = true }, new(list, 8, []) { TypeObject = 96 }],
            MadeTypes = [new(list), new(added)],
            Initializers = [new(constructor, 9, 10, 104)],
            StaticFields = [new(new(app, 0x04000001), "List<Added>.Empty", 108, 4, [108]), new(new(app, 0x04000002), null, 112, 4, [])],
        };

        var read = Read(KeptCompilationFacts.Of("options", new ModuleCompilationResult([], null!, 64) { PatchLedger = ledger })).PatchLedger!;

        Assert.Equal([(added, new(app, 0x02000005), true, null), (list, null, false, 96)],
            read.Types.Select(static type => (type.Identity, type.Definition, type.IsAbstract, type.TypeObject)));
        Assert.Equal(list.CanonicalName, read.Types[1].Identity.CanonicalName);
        Assert.Equal([list, added], read.MadeTypes.Select(static type => type.Identity));
        Assert.Equal(ledger.Initializers, read.Initializers);
        Assert.Equal(["List<Added>.Empty", null], read.StaticFields.Select(static field => field.Constructed));
    }

    // A compile served from the facts tells its build what this one told.
    [Fact]
    public void TheFactsKeepTheWarnings()
    {
        ProgramWarning warning = new(NetWasm.Compiler.Core.DiagnosticCode.MissingApi, "Unit.M()", "a member is missing");
        var result = new ModuleCompilationResult([], null!, 64);

        Assert.Equal([warning], Read(KeptCompilationFacts.Of("options", result with { Warnings = [warning] })).Warnings);
        Assert.Empty(Read(KeptCompilationFacts.Of("options", result)).Warnings);
    }

    // Every member comes back.
    [Fact]
    public void TheFactsKeepWhatChangedSinceTheBase()
    {
        var result = new ModuleCompilationResult([], null!, 64)
        {
            BaseChanges = new("base", [4, 7], [new(16, 3), new(40, 8)], 2),
        };

        var read = Read(KeptCompilationFacts.Of("options", result)).BaseChanges!;

        Assert.Equal("base", read.Base);
        Assert.Equal([4, 7], read.Functions);
        Assert.Equal([new(16, 3), new(40, 8)], read.Data);
        Assert.Equal(2, read.StateInitializer);
        Assert.Null(Read(KeptCompilationFacts.Of("options", result with { BaseChanges = null })).BaseChanges);
    }

    // The link of a compile served from the facts needs the native imports and the callback object again.
    [Fact]
    public void TheFactsKeepWhatTheNativeLinkNeeds()
    {
        var result = new ModuleCompilationResult([0x00, 0x61, 0x73, 0x6D], null!, 64)
        {
            NativeImports = [new("native_math", "add", [WasmValueType.I32, WasmValueType.I64], WasmValueType.F64)],
            NativeCallbackSupport = new([1, 2, 3], "digest",
                [new("symbol", "import", "export", null, [WasmValueType.I32], null)], ["application"], ["runtime"])
            {
                Trampolines = ["netwasm_calli_ii"],
            },
        };

        var read = Read(KeptCompilationFacts.Of("options", result));

        var import = Assert.Single(read.NativeImports);
        Assert.Equal(("native_math", "add", WasmValueType.F64), (import.LibraryName, import.EntryPoint, import.ReturnType));
        Assert.Equal([WasmValueType.I32, WasmValueType.I64], import.Parameters);
        var support = read.NativeCallbackSupport!;
        Assert.Equal([1, 2, 3], support.ObjectBytes);
        Assert.Equal("digest", support.Sha256);
        Assert.Equal(["application"], support.TemporaryApplicationExports);
        Assert.Equal(["runtime"], support.TemporaryRuntimeExports);
        Assert.Equal(["netwasm_calli_ii"], support.Trampolines);
        Assert.Equal("symbol", Assert.Single(support.Callbacks).NativeSymbol);
    }

    [Fact]
    public void NoFactsAreReadFromNothingOrFromAnotherShape()
    {
        Assert.Null(KeptCompilationFacts.Read(Nothing));
        Assert.Null(KeptCompilationFacts.Read(Nothing with { Facts = "{\"options\":"u8.ToArray() }));
        Assert.Null(KeptCompilationFacts.Read(Nothing with { Facts = "null"u8.ToArray() }));
        Assert.Throws<ArgumentNullException>(() => KeptCompilationFacts.Read(null!));
        Assert.Throws<ArgumentNullException>(() => KeptCompilationFacts.Of("options", new([], null!, 64)).In(null!));
    }

    // A large program's sidecars are longer than a value of the facts' JSON can be.
    [Fact]
    public void TheSidecarsAreKeptOutsideTheFactsText()
    {
        var facts = KeptCompilationFacts.Of("options", new([], null!, 64));
        var kept = (facts with { TypeSymbols = [1], MethodSymbols = new byte[200_000_000] }).In(Nothing);

        Assert.Equal(facts.In(Nothing).Facts, kept.Facts);
        Assert.Equal([1], kept.TypeSymbols);
        Assert.Equal(200_000_000, kept.MethodSymbols!.Length);
    }

    private static readonly NetWasm.Compiler.Wasm.Units.UnitKeptCompile Nothing = new([], [], [], []);

    private static KeptCompilationFacts Read(KeptCompilationFacts facts) => KeptCompilationFacts.Read(facts.In(Nothing))!;
}
