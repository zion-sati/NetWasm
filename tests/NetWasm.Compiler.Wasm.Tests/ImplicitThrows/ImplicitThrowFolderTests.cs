// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.ImplicitThrows;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Tests.ImplicitThrows;

// The fold runs each function before and after it: every input must end the same way, by the value returned, the notes
// written and the tags thrown, or by the same exception. Each function's branches cross the blocks the fold adds in one
// way (to the function's own block by br, br_if, br_table and a try_table's catch), so a wrong depth that still
// validates changes how an input ends.
public sealed class ImplicitThrowFolderTests
{
    // Imports: record(tag) and note(value); then managed.throw, which records its tag and throws it.
    private const int Record = 0;
    private const int Note = 1;
    private const int Throw = 2;
    private const int Imports = 2;
    private const byte I32 = 0x7F;

    private static readonly WasmFunctionType Check = WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4);
    private static readonly WasmFunctionType Effect = WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4);

    // Three throws of two kinds at two depths, one of them in a loop.
    private static readonly byte[] Checks = Body(
        [0x02, 0x40],
        Get(0), Const(10), [0x4F], Tail(2),
        Get(0), [0x45], Tail(1),
        [0x03, 0x40], Get(0), Const(7), [0x46], Tail(2), [0x0B],
        [0x0B],
        Get(0), Const(3), [0x6C]);

    // br and br_if to the function's own block, with its value.
    private static readonly byte[] FunctionBranches = Body(
        [0x02, 0x40],
        Get(0), Const(3), [0x46], [0x04, 0x40], Const(33), [0x0C, 0x02], [0x0B],
        Const(44), Get(0), Const(4), [0x46], [0x0D, 0x01], [0x1A],
        Get(0), Const(9), [0x4B], Tail(3),
        [0x0B],
        Const(55));

    // A br_table whose third target is the function's own block.
    private static readonly byte[] Table = Body(
        [0x02, 0x40], [0x02, 0x40],
        Get(0), Const(50), [0x4B], Tail(4),
        Get(0), [0x0E, 0x03, 0x00, 0x01, 0x02, 0x01],
        [0x0B], Const(100), [0x10, Note],
        [0x0B], Const(200), [0x10, Note]);

    // A throw at the body's top level, which the fold leaves, and a try_table whose catch_all lands on the function's
    // own block, around a throw the fold must leave in it.
    private static readonly byte[] Caught = Body(
        Get(0), Const(60), [0x4B], Tail(5),
        [0x1F, 0x40, 0x01, 0x02, 0x00],
        Get(0), Const(7), [0x46], Tail(6),
        Const(30), [0x10, Note],
        [0x0B],
        Const(40), [0x10, Note]);

    private static readonly byte[] Plain = Body(Get(0), Const(1), [0x6A]);

    private static readonly int[] Inputs = [0, 1, 2, 3, 4, 5, 7, 9, 10, 51, 61];
    private static readonly int[] FoldedTags = [1, 2, 3, 4];
    private static readonly string[] Exports = ["checks", "branches", "table", "caught", "plain"];

    [Fact]
    public void EveryInputEndsAsItDidBeforeTheFold()
    {
        var before = Functions();
        var after = Functions();
        Folder().Fold(after, Imports, OptionalFunctionIndex.At(Throw));

        var unfolded = Run(Build(before));
        var folded = Run(Build(after));

        Assert.Equal(unfolded, folded);
        // How the inputs end, so that a fold that broke both alike still fails.
        Assert.Equal("15", folded[("checks", 5)]);
        Assert.Equal("threw [2]", folded[("checks", 10)]);
        Assert.Equal("threw [1]", folded[("checks", 0)]);
        Assert.Equal("threw [2]", folded[("checks", 7)]);
        Assert.Equal("33", folded[("branches", 3)]);
        Assert.Equal("44", folded[("branches", 4)]);
        Assert.Equal("55", folded[("branches", 0)]);
        Assert.Equal("threw [3]", folded[("branches", 10)]);
        Assert.Equal("notes [100,200]", folded[("table", 0)]);
        Assert.Equal("notes [200]", folded[("table", 1)]);
        Assert.Equal("notes []", folded[("table", 2)]);
        Assert.Equal("notes [200]", folded[("table", 3)]);
        Assert.Equal("threw [4]", folded[("table", 51)]);
        Assert.Equal("notes [30,40]", folded[("caught", 0)]);
        Assert.Equal("notes [] recorded [6]", folded[("caught", 7)]);
        Assert.Equal("threw [5]", folded[("caught", 61)]);
    }

    [Fact]
    public void EachFoldedKindGetsOneNeverInlinedThrowFunctionAfterEveryOtherFunctionInKindOrder()
    {
        var functions = Functions();
        var count = functions.Count;

        Folder().Fold(functions, Imports, OptionalFunctionIndex.At(Throw));

        // The throws at caught's top level (tag 5) and in its try_table (tag 6) stay, so their kinds have no function.
        Assert.Equal(
            FoldedTags.Select(static tag => "managed.throw." + RuntimeExceptionGetters.KindOf(tag)),
            functions.Skip(count).Select(static function => function.Name));
        for (var tag = 1; tag <= 4; tag++)
        {
            var function = functions[count + tag - 1];
            Assert.True(function.IsNoInlining);
            Assert.Empty(function.Type.Parameters);
            Assert.Equal(CliValueKind.Void, function.Type.Result);
            Assert.Equal([0x00, 0x41, (byte)tag, 0x10, Throw, 0x00, 0x0B], function.Body);
        }
        Assert.Same(Caught, functions[4].Body);
        Assert.Same(Plain, functions[5].Body);
    }

    [Fact]
    public void AFoldedBodyBranchesToItsKindsBlocksAndEndsInTheirThrows()
    {
        var functions = Functions();

        Folder().Fold(functions, Imports, OptionalFunctionIndex.At(Throw));

        // Checks throws tags 1 and 2, so tag 1's block is the outer one: a tag 2 throw one block deep branches one
        // block out, a tag 1 throw two, and the loop's tag 2 throw two.
        var first = Imports + functions.Count - 4;
        Assert.Equal(Body(
            [0x02, 0x40, 0x02, 0x40],
            [0x02, 0x40],
            Get(0), Const(10), [0x4F], [0x0D, 0x01],
            Get(0), [0x45], [0x0D, 0x02],
            [0x03, 0x40], Get(0), Const(7), [0x46], [0x0D, 0x02], [0x0B],
            [0x0B],
            Get(0), Const(3), [0x6C],
            [0x0F],
            [0x0B, 0x10, (byte)(first + 1), 0x00],
            [0x0B, 0x10, (byte)first, 0x00]), functions[1].Body);
    }

    [Fact]
    public void TheCallSitesLoseTheFoldedCallsAndEndWithTheBlocksCalls()
    {
        var functions = Functions();
        functions[1] = functions[1] with { CallSites = [11, 12, 13] };
        functions[3] = functions[3] with { CallSites = [21, 22, 23] };
        functions[5] = functions[5] with { CallSites = [] };

        Folder().Fold(functions, Imports, OptionalFunctionIndex.At(Throw));

        // Checks makes no other call: its three throws give way to its two blocks' calls.
        Assert.Equal([0, 0], functions[1].CallSites);
        // Table's throw was its first call, before the two notes.
        Assert.Equal([22, 23, 0], functions[3].CallSites);
        Assert.Empty(functions[5].CallSites);
    }

    // ref.func takes a function's reference without calling it, so it has no call site.
    [Fact]
    public void AFunctionReferenceIsNoCallSite()
    {
        var functions = Functions();
        functions[5] = functions[5] with
        {
            Body = Body([0xD2, Throw, 0x1A], Get(0), [0x10, Note], [0x02, 0x40], Get(0), Tail(2), [0x0B], Get(0)),
            CallSites = [31, 32],
        };

        Folder().Fold(functions, Imports, OptionalFunctionIndex.At(Throw));

        Assert.Equal([31, 0], functions[5].CallSites);
    }

    [Fact]
    public void WithoutAThrowFunctionOrAThrowToFoldNothingChanges()
    {
        var functions = Functions();
        var bodies = functions.Select(static function => function.Body).ToArray();

        Folder().Fold(functions, Imports, OptionalFunctionIndex.Missing);
        Folder().Fold(functions, Imports, OptionalFunctionIndex.At(Throw + 100));

        Assert.Equal(bodies, functions.Select(static function => function.Body));
    }

    // Each if sits in a block: one at the body's top level stays whatever it holds (AThrowAtTheBodysTopLevelStays).
    [Fact]
    public void AThrowWhoseIfIsNotOnlyTheThrowStays()
    {
        byte[][] bodies =
        [
            // An else arm.
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Throw, 0x00, 0x05, 0x0B]),
            // A value-typed if.
            Body([0x02, I32], Get(0), [0x04, I32, 0x41, 0x02, 0x10, Throw, 0x00, 0x0B], [0x0B]),
            // A tag past the kinds, and none.
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x11, 0x10, Throw, 0x00, 0x0B]),
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x00, 0x10, Throw, 0x00, 0x0B]),
            // Another callee, and a call that returns.
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Record, 0x00, 0x0B]),
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Throw, 0x0B]),
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Throw, 0x00, 0x00, 0x0B]),
            // A tag that is not a constant.
            InBlock(Get(0), [0x04, 0x40, 0x20, 0x00, 0x10, Throw, 0x00, 0x0B]),
            // Legacy exception handling, which the compiler does not write.
            InBlock([0x06, 0x40], Get(0), Tail(2), [0x19, 0x0B]),
        ];
        foreach (var body in bodies)
        {
            Assert.True(ImplicitThrowTailScanner.Scan(body, Throw).Tails.IsEmpty);
        }
    }

    // A body whose code is one block around the parts, then a constant result.
    private static byte[] InBlock(params byte[][] code) => Body([[0x02, 0x40], .. code, [0x0B], Const(1)]);

    // A check at the body's top level runs once a call, and wasm-opt would turn its br_if into an if around the rest of
    // the body: its throw stays where it is, and a throw in a block after it still folds.
    [Fact]
    public void AThrowAtTheBodysTopLevelStays()
    {
        var body = Body(Get(0), Tail(2), [0x02, 0x40], Get(0), Tail(3), [0x0B], Get(0), Tail(4));

        var scan = ImplicitThrowTailScanner.Scan(body, Throw);

        var tail = Assert.Single(scan.Tails);
        Assert.Equal((15, 1, 3), (tail.Start, tail.Depth, RuntimeExceptionGetters.Tag(tail.Kind)));
        // The calls before it are the top-level throw's, so it is the body's second.
        Assert.Equal(1, tail.Call);
    }

    [Fact]
    public void AnI64TagFoldsAndTheThrowFunctionsPassTheirTagsAsTheTargetsReference()
    {
        var functions = new List<WasmFunctionDefinition>
        {
            new("throw", Effect, Body()),
            new("check", Check, Body([0x02, 0x40], Get(0), [0x04, 0x40, 0x42, 0x03, 0x10, 0x00, 0x00, 0x0B], [0x0B], Get(0))),
        };

        new ImplicitThrowFolder(new GeneratedFunctionWriterFactory(), new RecordingLayoutProvider(WasmTargetLayout.Wasm64))
            .Fold(functions, 0, OptionalFunctionIndex.At(0));

        Assert.Equal(Body([0x02, 0x40, 0x02, 0x40], Get(0), [0x0D, 0x01], [0x0B], Get(0), [0x0F], [0x0B, 0x10, 0x02, 0x00]),
            functions[1].Body);
        Assert.Equal([0x00, 0x42, 0x03, 0x10, 0x00, 0x00, 0x0B], functions[2].Body);
    }

    // Indices past 127 take more than one LEB128 byte: the throw function's in the throw the scan reads, and the throw
    // functions' in the calls the rewrite writes.
    [Fact]
    public void ThrowFunctionsPast127FoldWithTheirLongerIndices()
    {
        const int imported = 200;
        var functions = new List<WasmFunctionDefinition>
        {
            new("throw", Effect, Body()),
            new("check", Check, Body([0x02, 0x40], Get(0), [0x04, 0x40, 0x41, 0x03, 0x10, 0xC8, 0x01, 0x00, 0x0B], [0x0B], Get(0))),
        };

        Folder().Fold(functions, imported, OptionalFunctionIndex.At(imported));

        // The kind's throw function is the module's 203rd, after the two definitions.
        Assert.Equal(
            Body([0x02, 0x40, 0x02, 0x40], Get(0), [0x0D, 0x01], [0x0B], Get(0), [0x0F], [0x0B, 0x10, 0xCA, 0x01, 0x00]),
            functions[1].Body);
        Assert.Equal([0x00, 0x41, 0x03, 0x10, 0xC8, 0x01, 0x00, 0x0B], functions[2].Body);
    }

    // A try_table's catch and catch_ref name an exception tag before their label; catch_all and catch_all_ref do not.
    // Each label is read past the tag, and one that names the function's block moves past the fold's blocks.
    [Fact]
    public void ATryTablesCatchLabelsAreReadPastTheirTags()
    {
        var body = Body(
            [0x02, 0x40], Get(0), Tail(2), [0x0B],
            [0x1F, 0x40, 0x04, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x02, 0x00, 0x03, 0x00],
            [0x0B]);
        var scan = ImplicitThrowTailScanner.Scan(body, Throw);

        Assert.Equal([19, 22, 24, 26], scan.Labels.Select(static label => label.Start));
        Assert.All(scan.Labels, static label => Assert.True(label.NamesFunction));
        var folded = ImplicitThrowTailRewriter.Rewrite(
            body, scan, new Dictionary<ManagedExceptionKind, int> { [RuntimeExceptionGetters.KindOf(2)] = 9 }, []);
        Assert.Equal(Body(
            [0x02, 0x40],
            [0x02, 0x40], Get(0), [0x0D, 0x01], [0x0B],
            [0x1F, 0x40, 0x04, 0x00, 0x00, 0x01, 0x01, 0x00, 0x01, 0x02, 0x01, 0x03, 0x01],
            [0x0B],
            [0x0F],
            [0x0B, 0x10, 0x09, 0x00]), folded.Body);
    }

    [Fact]
    public void ABodyTheCompilerCannotHaveWrittenFailsTheFold()
    {
        var functions = new List<WasmFunctionDefinition> { new("broken", Check, [0x00, 0x20, 0x00]) };

        var failure = Assert.Throws<InvalidOperationException>(
            () => Folder().Fold(functions, Imports, OptionalFunctionIndex.At(Throw)));
        Assert.Contains("broken", failure.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => ImplicitThrowTailScanner.Scan([0x00, 0x0B, 0x01], Throw));
        // An if cut off before its block type, in a block so the scan reads it as a throw's if.
        Assert.Throws<InvalidDataException>(
            () => ImplicitThrowTailScanner.Scan([0x00, 0x02, 0x40, 0x20, 0x00, 0x04], Throw));
        // A branch label longer than a u32's five LEB128 bytes, and a throw's tag longer than an i64's ten.
        Assert.Throws<InvalidDataException>(
            () => ImplicitThrowTailScanner.Scan([0x00, 0x0C, 0x80, 0x80, 0x80, 0x80, 0x80, 0x00, 0x0B], Throw));
        var overlong = Assert.Throws<InvalidDataException>(() => ImplicitThrowTailScanner.Scan(
            [0x00, 0x02, 0x40, 0x04, 0x40, 0x41, .. Enumerable.Repeat((byte)0x80, 10), 0x00, 0x0B, 0x0B], Throw));
        Assert.Equal("A LEB128 is longer than ten bytes.", overlong.Message);
    }

    [Fact]
    public void TheFolderNeedsItsWritersAndLayout()
    {
        Assert.Throws<ArgumentNullException>(() => new ImplicitThrowFolder(null!, new RecordingLayoutProvider()));
        Assert.Throws<ArgumentNullException>(() => new ImplicitThrowFolder(new GeneratedFunctionWriterFactory(), null!));
    }

    private static ImplicitThrowFolder Folder() =>
        new(new GeneratedFunctionWriterFactory(), new RecordingLayoutProvider());

    private static List<WasmFunctionDefinition> Functions() =>
    [
        new("managed.throw", Effect, Body(Get(0), [0x10, Record], Get(0), [0x08, 0x00])),
        new("checks", Check, Checks),
        new("branches", Check, FunctionBranches),
        new("table", Effect, Table),
        new("caught", Effect, Caught),
        new("plain", Check, Plain),
    ];

    private static byte[] Build(List<WasmFunctionDefinition> functions) =>
        WasmModuleBuilderFactory.Create().Build(
            [
                new("test", "record", WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4)),
                new("test", "note", WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4)),
            ],
            "runtime",
            "memory",
            functions,
            [
                new("checks", Imports + 1), new("branches", Imports + 2), new("table", Imports + 3),
                new("caught", Imports + 4), new("plain", Imports + 5),
            ],
            [],
            includeManagedExceptionTag: true);

    // How each export ends on each input: "<value>", "notes [...]" (with "recorded [...]" when a caught throw recorded
    // its tag), or "threw [<tags recorded>]".
    private static Dictionary<(string, int), string> Run(byte[] module)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, module);
            var start = new ProcessStartInfo("node") { RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add("-e");
            start.ArgumentList.Add("""
                const fs = require('node:fs');
                const [path, names, inputs] = [process.argv[1], JSON.parse(process.argv[2]), JSON.parse(process.argv[3])];
                let notes = [], recorded = [];
                const memory = new WebAssembly.Memory({ initial: 1, maximum: 65535 });
                const imports = { test: { record: t => recorded.push(t), note: v => notes.push(v) }, runtime: { memory } };
                const instance = new WebAssembly.Instance(new WebAssembly.Module(fs.readFileSync(path)), imports);
                const out = [];
                for (const name of names) for (const input of inputs) {
                  notes = []; recorded = [];
                  let ends;
                  try {
                    const value = instance.exports[name](input);
                    ends = value === undefined
                      ? `notes [${notes}]` + (recorded.length ? ` recorded [${recorded}]` : '')
                      : `${value}`;
                  } catch (e) {
                    if (!(e instanceof WebAssembly.Exception)) throw e;
                    ends = `threw [${recorded}]`;
                  }
                  out.push([name, input, ends]);
                }
                console.log(JSON.stringify(out));
                """);
            start.ArgumentList.Add(path);
            start.ArgumentList.Add(JsonSerializer.Serialize(Exports));
            start.ArgumentList.Add(JsonSerializer.Serialize(Inputs));
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, error);
            return JsonSerializer.Deserialize<JsonElement[][]>(output)!
                .ToDictionary(row => (row[0].GetString()!, row[1].GetInt32()), row => row[2].GetString()!);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] Tail(int tag) => [0x04, 0x40, 0x41, (byte)tag, 0x10, Throw, 0x00, 0x0B];

    private static byte[] Get(int local) => [0x20, (byte)local];

    private static byte[] Const(int value) => value is >= 0 and < 64
        ? [0x41, (byte)value]
        : [0x41, (byte)(value & 0x7F | 0x80), (byte)(value >> 7)];

    // A body with no locals: its code, then its end.
    private static byte[] Body(params byte[][] code) => [0x00, .. code.SelectMany(static part => part), 0x0B];
}
