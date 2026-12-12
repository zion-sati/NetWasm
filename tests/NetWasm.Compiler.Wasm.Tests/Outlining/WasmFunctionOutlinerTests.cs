// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using NetWasm.Compiler.Wasm.Outlining;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

// The outliner runs each function before and after it: every input must end the same way, by the value returned and the
// notes written, or by a throw. Each region starts at a call of the marker and ends at the first instruction at its
// depth that does not fall through, and each function reaches its regions' ways out: a return, branches out to blocks
// and a loop, br_if out, locals the body reads after a branch out, a loop inside the region, a throw inside a
// try_table, i64, f64 and v128 locals, and two regions in one body.
public sealed class WasmFunctionOutlinerTests
{
    private const int Note = 0;
    private const int Imports = 1;
    private const int Marker = Imports;
    private const byte I32 = 0x7F;
    private const byte I64 = 0x7E;
    private const byte F64 = 0x7C;
    private const byte V128 = 0x7B;

    private static readonly WasmFunctionType Unary = WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4);
    private static readonly byte[] Call = [0x10, Marker];
    private static readonly byte[] End = [0x0B];
    private static readonly byte[] Block = [0x02, 0x40];
    private static readonly byte[] If = [0x04, 0x40];
    private static readonly byte[] Return = [0x0F];

    // x < 5: x + 1; otherwise notes x + 100 and returns it.
    private static readonly byte[] Returns = Body(Locals(I32),
        Block, Get(0), Const(5), [0x48], BrIf(0),
        Call, Get(0), Const(100), [0x6A], Set(1), Get(1), [0x10, Note], Get(1), Return,
        End,
        Get(0), Const(1), [0x6A]);

    // x > 3: 7x + 1, the region's write read after the block it branches out of; otherwise x + 1.
    private static readonly byte[] Exit = Body(Locals(I32),
        Block, Block, Get(0), Const(3), [0x4A, 0x45], BrIf(0),
        Call, Get(0), Const(7), [0x6C], Set(1), Br(1),
        End, Get(0), Set(1),
        End,
        Get(1), Const(1), [0x6A]);

    // Four ways out: x = 1 branches out (br_if) before writing r, x = 2 returns from inside an if, x = 3 branches to
    // the inner block (br_if) and any other x to the outer one (br); x = 0 skips the region.
    private static readonly byte[] Ways = Body(Locals(I32),
        Block, Block, Get(0), [0x45], BrIf(0),
        Call,
        Get(0), Const(1), [0x46], BrIf(1),
        Get(0), Const(10), [0x6C], Set(1),
        Get(0), Const(2), [0x46], If, Get(1), Const(1), [0x6A], Return, End,
        Get(0), Const(3), [0x46], BrIf(0),
        Br(1),
        End, Get(1), Const(1000), [0x6A], Set(1),
        End,
        Get(1));

    // x > 0: the sum of 0 to x - 1, by a loop inside the region, which reads its locals before it writes them.
    private static readonly byte[] Loop = Body(Locals(I32, I32),
        Get(0), Const(0), [0x4A], If,
        Call,
        [0x03, 0x40], Get(2), Get(1), [0x6A], Set(2), Get(1), Const(1), [0x6A], Tee(1), Get(0), [0x48], BrIf(0), End,
        Get(2), Return,
        End,
        Const(-1));

    // A region in a try_table whose catch_all lands after it: x = 1 throws from the region and returns -1; any other x
    // returns x + 5. The handler reads nothing the region writes.
    private static readonly byte[] Caught = Body(Locals(I32),
        Block, [0x1F, 0x40, 0x01, 0x02, 0x00],
        Call, Const(5), Set(1), Get(0), Const(1), [0x46], If, Const(0), [0x08, 0x00], End, Get(1), Get(0), [0x6A], Return,
        End,
        End,
        Const(-1));

    // i64, f64 and v128 locals: x >= 2 notes 7 and returns 3x + x / 2; otherwise 2x.
    private static readonly byte[] Typed = Body(Locals(I64, F64, V128),
        Get(0), [0xAC], Set(1), Get(0), [0xB7], Set(2),
        Block, Get(0), Const(2), [0x48], BrIf(0),
        Call,
        Get(1), [0x42, 0x03, 0x7E], Set(1),
        Get(2), [0x44, 0, 0, 0, 0, 0, 0, 0xE0, 0x3F, 0xA2], Set(2),
        [0xFD, 0x0C, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], Set(3),
        Get(3), [0xFD, 0x1B, 0x00], [0x10, Note],
        Br(0),
        End,
        Get(1), [0xA7], Get(2), [0xAA], [0x6A]);

    // Two regions: x >= 5 writes 2x and branches out; x >= 8 then returns r + 3.
    private static readonly byte[] Two = Body(Locals(I32),
        Block, Get(0), Const(5), [0x48], BrIf(0), Call, Get(0), Const(2), [0x6C], Set(1), Br(0), End,
        Block, Get(0), Const(8), [0x48], BrIf(0), Call, Get(1), Const(3), [0x6A], Return, End,
        Get(1));

    // A region that falls into the end of its try_table, the way a leave writes its target and goes on to the code past
    // the try_table, which reads r: x = 0 skips the region (1001), x = 1 falls through (1011), any other x branches out
    // of the try_table by br_if (10x).
    private static readonly byte[] Falls = Body(Locals(I32, I32),
        Block, Block, [0x1F, 0x40, 0x01, 0x02, 0x00],
        Get(0), [0x45], BrIf(0),
        Call, Get(0), Const(10), [0x6C], Set(1), Get(0), Const(1), [0x6B], Set(2), Get(2), BrIf(2),
        End,
        Get(1), Const(1000), [0x6A], Set(1),
        End,
        Get(1), Const(1), [0x6A], Set(1),
        End,
        Get(1));

    // A region at the body's top level that falls into the body's end, which returns its value: 3x.
    private static readonly byte[] Tail = Body(Locals(), Call, Get(0), Const(3), [0x6C]);

    private static readonly byte[] Plain = Body(Locals(), Get(0), Const(1), [0x6A]);

    private static readonly int[] Inputs = [0, 1, 2, 3, 4, 5, 7, 8, 9, 10];
    private static readonly string[] Exports =
        ["returns", "exit", "ways", "loop", "caught", "typed", "two", "falls", "tail", "plain"];

    [Fact]
    public void EveryInputEndsAsItDidBeforeTheRegionsMoved()
    {
        var before = Functions();
        var after = Functions();
        new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(after, Imports, new MarkerSelector());

        var kept = Run(Build(before));
        var outlined = Run(Build(after));

        Assert.Equal(kept, outlined);
        // How the inputs end, so that an outliner that broke both alike still fails.
        Assert.Equal("4 notes []", outlined[("returns", 3)]);
        Assert.Equal("107 notes [107]", outlined[("returns", 7)]);
        Assert.Equal("3 notes []", outlined[("exit", 2)]);
        Assert.Equal("29 notes []", outlined[("exit", 4)]);
        Assert.Equal("1000 notes []", outlined[("ways", 0)]);
        Assert.Equal("0 notes []", outlined[("ways", 1)]);
        Assert.Equal("21 notes []", outlined[("ways", 2)]);
        Assert.Equal("1030 notes []", outlined[("ways", 3)]);
        Assert.Equal("40 notes []", outlined[("ways", 4)]);
        Assert.Equal("-1 notes []", outlined[("loop", 0)]);
        Assert.Equal("10 notes []", outlined[("loop", 5)]);
        Assert.Equal("-1 notes []", outlined[("caught", 1)]);
        Assert.Equal("12 notes []", outlined[("caught", 7)]);
        Assert.Equal("2 notes []", outlined[("typed", 1)]);
        Assert.Equal("17 notes [7]", outlined[("typed", 5)]);
        Assert.Equal("0 notes []", outlined[("two", 4)]);
        Assert.Equal("14 notes []", outlined[("two", 7)]);
        Assert.Equal("19 notes []", outlined[("two", 8)]);
        Assert.Equal("1001 notes []", outlined[("falls", 0)]);
        Assert.Equal("1011 notes []", outlined[("falls", 1)]);
        Assert.Equal("70 notes []", outlined[("falls", 7)]);
        Assert.Equal("27 notes []", outlined[("tail", 9)]);
    }

    [Fact]
    public void EachRegionGetsANeverInlinedFunctionPastEveryOtherInRegionOrder()
    {
        var functions = Functions();
        var count = functions.Count;

        new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(functions, Imports, new MarkerSelector());

        Assert.Equal(
            ["returns", "exit", "ways", "loop", "caught", "typed", "two", "two", "falls", "tail"],
            functions.Skip(count).Select(static function => function.Name[..function.Name.IndexOf('.')]));
        Assert.Equal(
            ["two.outlined.0", "two.outlined.1"], functions.Skip(count + 6).Take(2).Select(static function => function.Name));
        Assert.All(functions.Skip(count), static function =>
        {
            Assert.True(function.IsNoInlining);
            Assert.Null(function.Method);
        });
        // No call of the marker is left, and the body with no region is the one it was.
        var scanner = new WasmIndexOperandScanner();
        Assert.All(functions, function => Assert.DoesNotContain(
            scanner.Scan(function.Body),
            operand => operand.Space == WasmIndexSpace.Function && operand.Index == Marker));
        Assert.Same(Plain, functions[count - 1].Body);
    }

    [Fact]
    public void AFunctionTakesItsInputsAndReturnsTheResultsTheOutputsAndTheWay()
    {
        var functions = Functions();
        var count = functions.Count;

        new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(functions, Imports, new MarkerSelector());

        // returns: takes x, declares the region's own local, returns the body's result.
        Assert.True(Unary.SameAs(functions[count].Type));
        Assert.Equal(
            Body(Locals(I32), Get(0), Const(100), [0x6A], Set(1), Get(1), [0x10, Note], Get(1), Return),
            functions[count].Body);
        // returns' body calls the function where the region was, and returns what it returns.
        Assert.Equal(
            Body(Locals(I32), Block, Get(0), Const(5), [0x48], BrIf(0), Get(0), [0x10, (byte)(Imports + count)], Return, End,
                Get(0), Const(1), [0x6A]),
            functions[1].Body);
        // ways: takes x and r, and returns its result, r, and the way: return, out, mid.
        var ways = functions[count + 2].Type;
        Assert.Equal([CliValueKind.I4, CliValueKind.I4], ways.Parameters);
        Assert.Equal([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4], ways.Results);
        // The way's number goes through a local past the body's others, and r is stored back before the branches.
        Assert.Equal(
            Body(Locals(I32, I32),
                Block, Block, Get(0), [0x45], BrIf(0),
                Get(0), Get(1), [0x10, (byte)(Imports + count + 2)], Set(2), Set(1),
                Get(2), Const(0), [0x46], BrIf(2),
                Get(2), Const(1), [0x46], BrIf(1),
                Br(0),
                End, Get(1), Const(1000), [0x6A], Set(1),
                End,
                Get(1)),
            functions[3].Body);
        // typed: takes and gives back a and b, by their types; the v128 local is its own.
        var typed = functions[count + 5];
        Assert.Equal([CliValueKind.I8, CliValueKind.F8], typed.Type.Parameters);
        Assert.Equal([CliValueKind.I8, CliValueKind.F8], typed.Type.Results);
        Assert.Equal([0x01, 0x01, V128], typed.Body[..3]);
    }

    [Fact]
    public void TheCallSitesSplitBetweenTheBodyAndItsFunctions()
    {
        var functions = Functions();
        var count = functions.Count;
        // returns calls the marker and then note; two calls the marker twice.
        functions[1] = functions[1] with { CallSites = [11, 12] };
        functions[7] = functions[7] with { CallSites = [21, 22] };

        new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(functions, Imports, new MarkerSelector());

        Assert.Equal([0], functions[1].CallSites);
        Assert.Equal([12], functions[count].CallSites);
        Assert.Equal([0, 0], functions[7].CallSites);
        Assert.Empty(functions[count + 6].CallSites);
        Assert.Empty(functions[2].CallSites);
    }

    [Fact]
    public void AKeptRegionLosesOnlyItsMarker()
    {
        var before = Functions();
        var after = Functions();
        var count = after.Count;

        new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(after, Imports, new MarkerSelector(keep: true));

        Assert.Equal(count, after.Count);
        Assert.Equal(Body(Locals(I32),
            Block, Get(0), Const(5), [0x48], BrIf(0),
            Get(0), Const(100), [0x6A], Set(1), Get(1), [0x10, Note], Get(1), Return,
            End,
            Get(0), Const(1), [0x6A]), after[1].Body);
        Assert.Equal(Run(Build(before)), Run(Build(after)));
    }

    [Fact]
    public void AHandlerThatMayReadARegionsWriteFailsTheRegionUnlessItsSelectorSaysNoHandlerDoes()
    {
        // caught's handler reads w instead of returning -1.
        var reads = Body(Locals(I32),
            Block, [0x1F, 0x40, 0x01, 0x02, 0x00],
            Call, Const(5), Set(1), Get(0), Const(1), [0x46], If, Const(0), [0x08, 0x00], End, Get(1), Get(0), [0x6A], Return,
            End,
            End,
            Get(1));

        var failure = Assert.Throws<InvalidOperationException>(() => Outline(reads, new MarkerSelector(ignoreWrites: false)));
        Assert.Contains("reads", failure.Message, StringComparison.Ordinal);
        Assert.Contains("writes local 1 under a try_table", failure.Message, StringComparison.Ordinal);

        Assert.Equal(3, Outline(reads, new MarkerSelector(ignoreWrites: true)).Count);
    }

    [Fact]
    public void ARegionThatCannotMoveAsItIsFailsNamingItsFunction()
    {
        // Each case is a body and its region: one that falls through mid-block, out of a loop and out of a block with a
        // result, ends outside its depth, closes a construct, branches out with a value, by br_table and by br_if with
        // the results, drops what is no call of a function that takes and returns nothing, holds a legacy try, and ends
        // past the body.
        (byte[] Body, int Start, int End, int Drop, string Why)[] cases =
        [
            (Body(Locals(), Call, Get(0), [0x1A], Get(0)), 0, 1, 1, "falls through, not into its block's end"),
            (Body(Locals(), [0x03, 0x40], Call, Get(0), [0x1A], End, Get(0)), 1, 3, 1, "falls out of a loop's body"),
            (Body(Locals(), [0x02, I32], Call, Get(0), End), 1, 2, 1, "falls out of its block with values"),
            (Body(Locals(), Block, Call, Br(0), End, Get(0)), 1, 3, 1, "ends at depth 0"),
            (Body(Locals(), Block, Call, End, Block, Br(0), End, Get(0)), 1, 4, 1, "closes at instruction 2"),
            (Body(Locals(), [0x02, I32], Call, Get(0), Br(0), End), 1, 3, 1, "with values"),
            (Body(Locals(), Block, Call, Get(0), [0x0E, 0x00, 0x01], End, Get(0)), 1, 3, 1, "by 0x0e"),
            (Body(Locals(), Call, Get(0), Get(0), BrIf(0), [0x00]), 0, 4, 1, "by br_if"),
            (Body(Locals(), Get(0), [0x1A], [0x00]), 0, 2, 2, "no call of a function"),
            (Body(Locals(), Call, [0x06, 0x40], [0x00], End, [0x00]), 0, 4, 1, "legacy exception handling"),
            (Body(Locals(), Call, [0x00]), 0, 5, 1, "outside the body"),
        ];
        foreach (var (body, start, end, drop, why) in cases)
        {
            var failure = Assert.Throws<InvalidOperationException>(() =>
                Outline(body, new FixedSelector(new WasmOutlineRegion(start, end, WasmOutlineRegionKind.Tail, drop, false))));
            Assert.Contains("Function region", failure.Message, StringComparison.Ordinal);
            Assert.Contains(why, failure.Message, StringComparison.Ordinal);
        }
        // Two regions that overlap.
        var overlap = Body(Locals(), Call, Call, [0x00]);
        Assert.Contains("overlaps", Assert.Throws<InvalidOperationException>(() => Outline(overlap, new FixedSelector(
            new WasmOutlineRegion(0, 2, WasmOutlineRegionKind.Tail, 1, false),
            new WasmOutlineRegion(1, 2, WasmOutlineRegionKind.Tail, 1, false)))).Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ABodyTheDecoderCannotReadFailsTheOutliner()
    {
        var functions = new List<WasmFunctionDefinition>
        {
            new("marker", WasmFunctionType.Create(CliValueKind.Void), Body(Locals())),
            new("region", Unary, [0x00, 0x10, Marker, 0x0B, 0x0B]),
        };

        var failure = Assert.Throws<InvalidOperationException>(() =>
            new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(functions, Imports, new MarkerSelector()));
        Assert.Contains("Function region", failure.Message, StringComparison.Ordinal);
        Assert.Contains("past its last end", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDecoderPairsEachConstructsOpenerElseAndEnd()
    {
        var body = new WasmBody(
            new("f", Unary, Body(Locals(I64), Block, Get(0), If, Get(0), [0x05], Get(0), End, [0x1A], End, Get(0))),
            WasmTargetLayout.Wasm32);

        Assert.Equal([WasmValueType.I32, WasmValueType.I64], body.Locals);
        Assert.Equal(1, body.ParameterCount);
        Assert.Equal([WasmValueType.I32], body.Results);
        Assert.Equal(
            [
                (0x02, 0, 8, -1), (0x20, 1, -1, 0), (0x04, 1, 6, 0), (0x20, 2, -1, 2), (0x05, 1, 6, 0),
                (0x20, 2, -1, 2), (0x0B, 1, 2, 0), (0x1A, 1, -1, 0), (0x0B, 0, 0, -1), (0x20, 0, -1, -1), (0x0B, 0, -1, -1),
            ],
            body.Instructions.Select(static instruction =>
                ((int)instruction.Opcode, instruction.Depth, instruction.Match, instruction.Enclosing)));
        Assert.Equal(0u, body.Instructions[1].Index);
    }

    [Fact]
    public void BodiesDecodeWhenSelectorsReadThem()
    {
        // No locals, then code that goes on past its last end.
        byte[] malformed = [0x00, 0x0B, 0x0B];

        Assert.Equal(malformed, Outline(malformed, new MarkerSelector())[1].Body);
        Assert.Contains("past its last end", Assert.Throws<InvalidOperationException>(() =>
            Outline(malformed, new FixedSelector(new WasmOutlineRegion(0, 0, WasmOutlineRegionKind.Tail, 0, false)))).Message);
    }

    [Fact]
    public void TheOutlinerNeedsItsLayouts()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmFunctionOutliner(null!));
    }

    private static List<WasmFunctionDefinition> Outline(byte[] body, IWasmOutlineRegionSelector selector)
    {
        var functions = new List<WasmFunctionDefinition>
        {
            new("marker", WasmFunctionType.Create(CliValueKind.Void), Body(Locals())),
            new("region", Unary, body),
        };
        new WasmFunctionOutliner(new RecordingLayoutProvider()).Outline(functions, Imports, selector);
        return functions;
    }

    private static List<WasmFunctionDefinition> Functions() =>
    [
        new("marker", WasmFunctionType.Create(CliValueKind.Void), Body(Locals())),
        new("returns", Unary, Returns),
        new("exit", Unary, Exit),
        new("ways", Unary, Ways),
        new("loop", Unary, Loop),
        new("caught", Unary, Caught),
        new("typed", Unary, Typed),
        new("two", Unary, Two),
        new("falls", Unary, Falls),
        new("tail", Unary, Tail),
        new("plain", Unary, Plain),
    ];

    // Each call of the marker starts a region, which ends at the first instruction at its depth that does not fall
    // through, or at its block's last instruction.
    private sealed class MarkerSelector(bool keep = false, bool ignoreWrites = true) : IWasmOutlineRegionSelector
    {
        public ImmutableArray<WasmOutlineRegion> Select(WasmBody body)
        {
            if (body.Bytes.AsSpan().IndexOf([(byte)0x10, (byte)Marker]) < 0) return [];
            var regions = ImmutableArray.CreateBuilder<WasmOutlineRegion>();
            var instructions = body.Instructions;
            for (var start = 0; start < instructions.Length; start++)
            {
                if (instructions[start].Opcode != 0x10 || instructions[start].Index != Marker) continue;
                var depth = instructions[start].Depth;
                var end = start + 1;
                while (instructions[end].Depth != depth || instructions[end].Opcode is not (0x00 or 0x0C or 0x0F))
                {
                    if (instructions[end].Depth < depth || end == instructions.Length - 1)
                    {
                        end--;
                        break;
                    }
                    end++;
                }
                regions.Add(new(start, end, keep ? WasmOutlineRegionKind.Kept : WasmOutlineRegionKind.Tail, 1, ignoreWrites));
                start = end;
            }
            return regions.ToImmutable();
        }
    }

    // The regions it is given, in every body but the marker's.
    private sealed class FixedSelector(params WasmOutlineRegion[] regions) : IWasmOutlineRegionSelector
    {
        public ImmutableArray<WasmOutlineRegion> Select(WasmBody body) => body.Bytes.Length > 2 ? [.. regions] : [];
    }

    private static byte[] Build(List<WasmFunctionDefinition> functions) =>
        WasmModuleBuilderFactory.Create().Build(
            [new("test", "note", WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))],
            "runtime",
            "memory",
            functions,
            [.. Exports.Select((name, index) => new WasmExport(name, Imports + 1 + index))],
            [],
            includeManagedExceptionTag: true);

    // How each export ends on each input: "<value> notes [...]", or "threw".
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
                let notes = [];
                const memory = new WebAssembly.Memory({ initial: 1, maximum: 65535 });
                const imports = { test: { note: v => notes.push(v) }, runtime: { memory } };
                const instance = new WebAssembly.Instance(new WebAssembly.Module(fs.readFileSync(path)), imports);
                const out = [];
                for (const name of names) for (const input of inputs) {
                  notes = [];
                  let ends;
                  try {
                    ends = `${instance.exports[name](input)} notes [${notes}]`;
                  } catch (e) {
                    if (!(e instanceof WebAssembly.Exception)) throw e;
                    ends = 'threw';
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

    private static byte[] Get(int local) => [0x20, (byte)local];

    private static byte[] Set(int local) => [0x21, (byte)local];

    private static byte[] Tee(int local) => [0x22, (byte)local];

    private static byte[] Br(int label) => [0x0C, (byte)label];

    private static byte[] BrIf(int label) => [0x0D, (byte)label];

    private static byte[] Const(int value)
    {
        var bytes = new List<byte> { 0x41 };
        while (true)
        {
            var current = (byte)(value & 0x7F);
            value >>= 7;
            var done = value == 0 && (current & 0x40) == 0 || value == -1 && (current & 0x40) != 0;
            bytes.Add(done ? current : (byte)(current | 0x80));
            if (done) return [.. bytes];
        }
    }

    // One local of each type, in order.
    private static byte[] Locals(params byte[] types) => [(byte)types.Length, .. types.SelectMany(static type => new byte[] { 1, type })];

    private static byte[] Body(byte[] locals, params byte[][] code) => [.. locals, .. code.SelectMany(static part => part), 0x0B];
}
