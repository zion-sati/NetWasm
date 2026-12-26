// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmHeldValuesTests
{
    private const byte F64 = 0x7C;
    private const byte Memory32 = 0x01;
    private const byte Shared32 = 0x03;
    private const byte Memory64 = 0x05;

    // (address, address, steps) -> (i32), for each address width.
    private static readonly (byte[], byte[])[] Types32 = [([I32, I32, I32], [I32])];
    private static readonly (byte[], byte[])[] Types64 = [([I64, I64, I32], [I32])];
    private static readonly byte[] NoLocals = [0x00];

    // Locals 3 and 4: one i32 and one f64.
    private static readonly byte[] TwoLocals = [0x02, 0x01, I32, 0x01, F64];

    // do { p[0] = p[0] + 1; } while (--steps); return p[0];
    private static readonly byte[] Count = Code(
        Op(Loop, Empty), Get(0), Get(0), Load(0), Const(1), Op(I32Add), Store(0), Get(2), Const(1), Op(I32Sub), Tee(2), Op(BrIf, 0), Op(End),
        Get(0), Load(0));

    // The held value's local comes after the parameters and the body's own locals, in a group of its own.
    [Fact]
    public void AHeldValuesLocalIsDeclaredAfterTheBodysOwn()
    {
        var module = Module(Types32, [new(0, TwoLocals, Count)], Memory32);

        var result = Values().Hold(module, keepsTraps: false);

        Assert.Equal(1, result.Held);
        Assert.Equal(
            Code(
                Op(0x03, 0x01, I32, 0x01, F64, 0x01, I32), Get(0), Load(0), Set(5), Op(Loop, Empty),
                Get(0), Get(0), Op(Drop), Get(5), Const(1), Op(I32Add), Tee(5), Store(0),
                Get(2), Const(1), Op(I32Sub), Tee(2), Op(BrIf, 0), Op(End), Get(0), Load(0), Op(End)),
            Assert.Single(Bodies(result.Module)));
    }

    // A function that holds nothing keeps its bytes next to one that does.
    [Fact]
    public void OnlyBodiesThatHoldAValueChange()
    {
        var module = Module(Types32, [new(0, NoLocals, Get(2)), new(0, NoLocals, Count), new(0, TwoLocals, Get(2))], Memory32);

        var result = Values().Hold(module, keepsTraps: false);

        Assert.Equal(1, result.Held);
        Assert.Equal(Bodies(module)[0], Bodies(result.Module)[0]);
        Assert.NotEqual(Bodies(module)[1], Bodies(result.Module)[1]);
        Assert.Equal(Bodies(module)[2], Bodies(result.Module)[2]);
    }

    // Threads may write a shared memory between two steps, and without a memory there is nothing to hold.
    [Theory]
    [InlineData(Shared32)]
    [InlineData(null)]
    public void AModuleWithoutAMemoryOfItsOwnThreadStaysAsItIs(byte? memory)
    {
        var module = memory is { } flags
            ? Module(Types32, [new(0, NoLocals, Count)], flags)
            : LoopLayoutModules.Module(Types32, [new(0, NoLocals, Count)]);

        var result = Values().Hold(module, keepsTraps: false);

        Assert.Equal(0, result.Held);
        Assert.Same(module, result.Module);
    }

    [Fact]
    public void AModuleWhoseLoopsHoldNothingStaysAsItIs()
    {
        var module = Module(Types32, [new(0, NoLocals, Get(2))], Memory32);

        Assert.Same(module, Values().Hold(module, keepsTraps: false).Module);
    }

    // A module that needs its traps holds only what no guard is needed for.
    [Fact]
    public void AModuleThatNeedsItsTrapsGetsNoGuard()
    {
        // The loop's first instruction may leave it, so the load behind needs a guard.
        var guarded = Code(Op(Block, Empty), Op(Loop, Empty), Get(2), Op(BrIf, 1), Count[2..^5], Op(End), Get(2));
        var module = Module(Types32, [new(0, NoLocals, Count), new(0, NoLocals, guarded)], Memory32);

        Assert.Equal(2, Values().Hold(module, keepsTraps: false).Held);
        var kept = Values().Hold(module, keepsTraps: true);
        Assert.Equal(1, kept.Held);
        Assert.Equal(Bodies(module)[1], Bodies(kept.Module)[1]);
    }

    // The sections that name code offsets are looked at before any is moved.
    [Fact]
    public void TheOffsetSectionsAreChecked()
    {
        var module = Module(Types32, [new(0, NoLocals, Count)], Memory32);
        var refuse = new Refusing();
        var values = new WasmHeldValues(refuse, new WasmLinearMemoryReader(), new WasmFunctionSignatureReader(), Planner(), new WasmCodeSectionRebuilder());

        Assert.Throws<InvalidOperationException>(() => values.Hold(module, keepsTraps: false));
    }

    // Every place, on either side of memory's end and of the address space's, gives what the plain loop gives, for one
    // step, several, and none where the loop is skipped by its own first test. The guarded loads run behind that test,
    // so an address outside memory traps in neither.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HeldValuesChangeNoResult(bool is64)
    {
        // block { loop { if (steps <= 0) break; p[offset] = p[offset] + x; steps--; } } return x + steps;
        byte[] Guarded(uint offset, byte load, byte store) => Code(
            Op(Block, Empty), Op(Loop, Empty), Get(2), Const(1), Op(I32LtS), Op(BrIf, 1),
            Get(0), Get(0), Op(load, 0), Unsigned(offset), Const(3), Op(I32Add), Op(store, 0), Unsigned(offset),
            Get(2), Const(1), Op(I32Sub), Set(2), Op(Br, 0), Op(End), Op(End), Get(2));
        var module = Module(is64 ? Types64 : Types32,
        [
            new(0, NoLocals, Guarded(0, 0x28, 0x36)),
            new(0, NoLocals, Guarded(16, 0x28, 0x36)),
            new(0, NoLocals, Guarded(65532, 0x28, 0x36)),
            new(0, NoLocals, Guarded(65533, 0x28, 0x36)),
            new(0, NoLocals, Guarded(uint.MaxValue, 0x28, 0x36)),
        ], is64 ? Memory64 : Memory32);

        var result = Values().Hold(module, keepsTraps: false);

        Assert.Equal(5, result.Held);
        var before = Run(module, is64);
        Assert.Equal(before, Run(result.Module, is64));
        // The last whole element of memory, and the one a byte further.
        Assert.StartsWith("0 ", before["f0(65532,3)"], StringComparison.Ordinal);
        Assert.StartsWith("trap", before["f0(65533,3)"], StringComparison.Ordinal);
        Assert.StartsWith("0 ", before["f0(65533,0)"], StringComparison.Ordinal);
        Assert.StartsWith("0 ", before["f2(0,3)"], StringComparison.Ordinal);
        Assert.StartsWith("trap", before["f3(0,3)"], StringComparison.Ordinal);
        // An address and an offset whose sum leaves the address space do not come back in at its start.
        Assert.StartsWith("trap", before["f1(-8,3)"], StringComparison.Ordinal);
    }

    [Fact]
    public void TheEditorHoldsTheValuesOfTheFileItReadsAndWritesTheResult()
    {
        var module = Module(Types32, [new(0, NoLocals, Count)], Memory32);
        var files = new MemoryFiles { ["in.wasm"] = module };
        var values = Values();
        var editor = new WasmCoreModuleHeldValueEditor(files, files, values);

        Assert.Equal(1, editor.Hold("in.wasm", "out.wasm", keepsTraps: false));
        Assert.Equal(values.Hold(module, keepsTraps: false).Module, files["out.wasm"]);
        Assert.Throws<ArgumentException>(() => editor.Hold(" ", "out.wasm", keepsTraps: false));
        Assert.Throws<ArgumentException>(() => editor.Hold("in.wasm", " ", keepsTraps: false));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleHeldValueEditor(null!, files, values));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleHeldValueEditor(files, null!, values));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleHeldValueEditor(files, files, null!));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var sections = new WasmOffsetSectionGuard();
        var memories = new WasmLinearMemoryReader();
        var signatures = new WasmFunctionSignatureReader();
        var rebuilder = new WasmCodeSectionRebuilder();
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValues(null!, memories, signatures, Planner(), rebuilder));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValues(sections, null!, signatures, Planner(), rebuilder));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValues(sections, memories, null!, Planner(), rebuilder));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValues(sections, memories, signatures, null!, rebuilder));
        Assert.Throws<ArgumentNullException>(() => new WasmHeldValues(sections, memories, signatures, Planner(), null!));
        Assert.Throws<ArgumentNullException>(() => Values().Hold(null!, keepsTraps: false));
    }

    private static WasmHeldValues Values() =>
        new(new WasmOffsetSectionGuard(), new WasmLinearMemoryReader(), new WasmFunctionSignatureReader(), Planner(), new WasmCodeSectionRebuilder());

    private static WasmHeldValuePlanner Planner() => new(new WasmHeldValueEntryWriter());

    private static byte[] Load(int offset) => [0x28, 2, .. Unsigned((uint)offset)];

    private static byte[] Store(int offset) => [0x36, 2, .. Unsigned((uint)offset)];

    // The module with one page of memory of the kind, which it exports with each function.
    private static byte[] Module((byte[] Parameters, byte[] Results)[] types, LoopLayoutFunction[] functions, byte memory)
    {
        var plain = LoopLayoutModules.Module(types, functions);
        var code = plain.Length - CodeSection(plain).Length;
        byte[] exports =
        [
            .. Unsigned((uint)functions.Length + 1), .. Name("m"), 0x02, 0x00,
            .. functions.SelectMany(static (_, index) => (byte[])[.. Name("f" + index), 0x00, .. Unsigned((uint)index)]),
        ];
        return [.. plain[..code], 0x05, 0x04, 0x01, memory, 0x01, 0x01, 0x07, .. Unsigned((uint)exports.Length), .. exports, .. plain[code..]];
    }

    private static byte[] CodeSection(byte[] module)
    {
        var bodies = Bodies(module);
        byte[] contents = [.. Unsigned((uint)bodies.Count), .. bodies.SelectMany(static body => (byte[])[.. Unsigned((uint)body.Length), .. body])];
        return [0x0A, .. Unsigned((uint)contents.Length), .. contents];
    }

    // What each function returns or how it stops, and a sum of the memory it leaves, by address and steps.
    private static Dictionary<string, string> Run(byte[] module, bool is64)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, module);
            var start = new ProcessStartInfo("node") { RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add("-e");
            start.ArgumentList.Add("""
                const compiled = new WebAssembly.Module(require('node:fs').readFileSync(process.argv[1]));
                const address = process.argv[2] === '64' ? BigInt : Number;
                const out = {};
                for (const { name, kind } of WebAssembly.Module.exports(compiled)) if (kind === 'function')
                  for (const at of [0, 4, 65516, 65520, 65532, 65533, 65536, -1, -4, -8, -16, 2147483644])
                    for (const steps of [0, 1, 3]) {
                      const { exports } = new WebAssembly.Instance(compiled);
                      let result;
                      try { result = exports[name](address(at), address(0), steps); } catch (error) { result = `trap ${error.message}`; }
                      out[`${name}(${at},${steps})`] = `${result} ${new Uint8Array(exports.m.buffer).reduce((sum, value, index) => (sum * 31 + value * index) | 0, 0)}`;
                    }
                console.log(JSON.stringify(out));
                """);
            start.ArgumentList.Add(path);
            start.ArgumentList.Add(is64 ? "64" : "32");
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, error);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(output)!;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class Refusing : IWasmOffsetSectionGuard
    {
        public void Check(byte[] coreModule, IReadOnlyList<WasmMergeRange> customSections) => throw new InvalidOperationException();
    }

    private sealed class MemoryFiles : Dictionary<string, byte[]>, IByteFileReader, IByteFileWriter
    {
        public byte[] Read(string path) => this[path];

        public void Write(string path, byte[] content) => this[path] = content;
    }
}
