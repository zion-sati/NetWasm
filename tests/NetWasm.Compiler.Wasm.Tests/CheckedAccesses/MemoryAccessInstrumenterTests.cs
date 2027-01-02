// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CheckedAccesses;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.ModuleEncoding;
using static NetWasm.Compiler.Wasm.Tests.CheckedAccesses.AccessBodies;
using static NetWasm.Compiler.Wasm.Tests.ImplicitThrows.ThrowBodies;

namespace NetWasm.Compiler.Wasm.Tests.CheckedAccesses;

// Each program runs as written and instrumented: memory must end the same, and the check must have been given every
// access, in order, with the address it really goes to and its bytes.
public sealed class MemoryAccessInstrumenterTests
{
    private const int Check = 0;
    private const int Imports = 1;
    private const int From = 40;
    private const int To = 512;
    private static readonly WasmFunctionType NoOperands = WasmFunctionType.Create(CliValueKind.Void);

    private sealed record Outcome(string Ends, long[][] Checks, string Memory);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EveryInstructionDoesWhatItDidAndIsCheckedWhereItGoes(WasmTarget target)
    {
        var is64 = target == WasmTarget.Wasm64;
        // Each offset's encoding has another length.
        uint[] offsets = [0, 7, 300];
        var programs = All.SelectMany(instruction => offsets.Select(offset => (Instruction: instruction, Offset: offset))).ToArray();

        var before = Run(target, instrument: false, [.. programs.Select(program => Body(program.Instruction, program.Offset, is64))]);
        var after = Run(target, instrument: true, [.. programs.Select(program => Body(program.Instruction, program.Offset, is64))]);

        for (var index = 0; index < programs.Length; index++)
        {
            var (instruction, offset) = programs[index];
            Assert.Equal("returned", before[index].Ends);
            Assert.Empty(before[index].Checks);
            Assert.Equal("returned", after[index].Ends);
            Assert.Equal(before[index].Memory, after[index].Memory);
            long[][] expected = instruction.Result == CliValueKind.Void
                ? [[From + offset, instruction.Size]]
                : [[From + offset, instruction.Size], [To, StoreOf(instruction.Result).Size]];
            Assert.True(expected.Length == after[index].Checks.Length &&
                expected.Zip(after[index].Checks).All(static pair => pair.First.SequenceEqual(pair.Second)),
                $"{instruction} at offset {offset}: {JsonSerializer.Serialize(after[index].Checks)}");
        }
        // Every store changed memory, so equal memories say something.
        Assert.All(before, outcome => Assert.NotEqual(Initial(), outcome.Memory));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EachRangeOfABulkInstructionIsChecked(WasmTarget target)
    {
        var is64 = target == WasmTarget.Wasm64;
        byte[][] bodies =
        [
            ImplicitThrows.ThrowBodies.Body(Address(is64, To), Address(is64, From), Address(is64, 100), [0xFC, 10, 0, 0]),
            ImplicitThrows.ThrowBodies.Body(Address(is64, To), Const(9), Address(is64, 33), [0xFC, 11, 0]),
        ];

        var before = Run(target, instrument: false, bodies);
        var after = Run(target, instrument: true, bodies);

        Assert.Equal(before.Select(static outcome => outcome.Memory), after.Select(static outcome => outcome.Memory));
        Assert.All(before, outcome => Assert.NotEqual(Initial(), outcome.Memory));
        long[][] copied = [[To, 100], [From, 100]];
        long[][] filled = [[To, 33]];
        Assert.Equal(copied, after[0].Checks);
        Assert.Equal(filled, after[1].Checks);
    }

    // A failed check stops before the access: memory is as it was.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void NothingIsWrittenOnceTheCheckStops(WasmTarget target)
    {
        var is64 = target == WasmTarget.Wasm64;

        var outcomes = Run(target, instrument: true, [.. Stores.Select(store => Body(store, 0, is64))], stops: true);

        Assert.All(outcomes, outcome =>
        {
            Assert.Equal("stopped", outcome.Ends);
            Assert.Single(outcome.Checks);
            Assert.Equal(Initial(), outcome.Memory);
        });
    }

    // The sum of an address and an offset past the end of the address space is not where the access goes, so the checked
    // function traps before it asks.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAddressThatWrapsAroundTrapsUnchecked(WasmTarget target)
    {
        var is64 = target == WasmTarget.Wasm64;

        var outcomes = Run(target, instrument: true, [.. All.Select(instruction => Body(instruction, 100, is64, from: -60))]);

        Assert.All(outcomes, outcome =>
        {
            Assert.Equal("trapped unreachable", outcome.Ends);
            Assert.Empty(outcome.Checks);
        });
    }

    // An offset from 2 GiB, which a signed constant encodes as a negative one.
    [Fact]
    public void AnOffsetInTheUpperHalfOfTheAddressSpaceKeepsItsValue()
    {
        var body = ImplicitThrows.ThrowBodies.Body(Address(false, 8), At(All[0], 0x8000_0010), [0x1A]);

        var outcome = Assert.Single(Run(WasmTarget.Wasm32, instrument: true, [body], stops: true));

        long[][] expected = [[0x8000_0018, 4]];
        Assert.Equal(expected, outcome.Checks);
    }

    [Fact]
    public void AFunctionThatAccessesNoMemoryIsLeftAsItIs()
    {
        var plain = new WasmFunctionDefinition("plain", NoOperands, ImplicitThrows.ThrowBodies.Body(Const(1), [0x1A])) { CallSites = [7] };
        var functions = new List<WasmFunctionDefinition> { plain };

        Instrumenter(WasmTarget.Wasm32).Instrument(functions, Imports, Check);

        Assert.Same(plain, Assert.Single(functions));
    }

    [Fact]
    public void AFunctionThatClearsUnusedMemoryIsLeftUnchecked()
    {
        var clear = new WasmFunctionDefinition("clear", NoOperands,
            ImplicitThrows.ThrowBodies.Body(Address(false, 0), Const(0), Address(false, 33), [0xFC, 11, 0]));
        var functions = new List<WasmFunctionDefinition> { clear with { ClearsUnusedMemory = true }, clear };

        Instrumenter(WasmTarget.Wasm32).Instrument(functions, Imports, Check);

        Assert.Equal(clear.Body, functions[0].Body);
        Assert.NotEqual(clear.Body, functions[1].Body);
    }

    // One function for each shape, last and in a fixed order, so that a compile gives the same module each time.
    [Fact]
    public void EachShapeGetsOneNeverInlinedFunctionAfterEveryOther()
    {
        var functions = new List<WasmFunctionDefinition>
        {
            new("first", NoOperands, ImplicitThrows.ThrowBodies.Body(
                Body(Stores[0], 0, false)[1..^1], Body(Stores[0], 4, false)[1..^1], Body(Named("v128.store16_lane"), 0, false)[1..^1])),
            new("second", NoOperands, ImplicitThrows.ThrowBodies.Body(Body(Named("i32.load8_u"), 0, false)[1..^1])),
        };

        Instrumenter(WasmTarget.Wasm32).Instrument(functions, Imports, Check);

        Assert.Equal(
            ["first", "second", "managed.checked.2d", "managed.checked.36", "managed.checked.fd59.lane1"],
            functions.Select(static function => function.Name));
        Assert.All(functions.Skip(2), static function => Assert.True(function.IsNoInlining));
    }

    // The new calls name no call of the program, and the program's own keep theirs.
    [Fact]
    public void CallSitesStayWithTheirCalls()
    {
        byte[] store = [.. Address(false, From), .. Value(CliValueKind.I4), .. At(Stores[0], 0)];
        var functions = new List<WasmFunctionDefinition>
        {
            new("calls", NoOperands, ImplicitThrows.ThrowBodies.Body(store, [0x10, 1], [0x10, 1], store, store, [0x10, 1])) { CallSites = [11, 12, 13] },
            new("unnamed", NoOperands, ImplicitThrows.ThrowBodies.Body(store, [0x10, 1])),
        };

        Instrumenter(WasmTarget.Wasm32).Instrument(functions, Imports, Check);

        long[] expected = [0, 11, 12, 0, 0, 13];
        Assert.Equal(expected, functions[0].CallSites.ToArray());
        Assert.Empty(functions[1].CallSites);
    }

    [Fact]
    public void AnAccessThatCannotBeCheckedStopsTheCompileAndNamesTheFunction()
    {
        byte[] atomic = ImplicitThrows.ThrowBodies.Body(Address(false, 8), [0xFE, 0x10, 2, 0, 0x1A]);
        var functions = new List<WasmFunctionDefinition>
        {
            new("fine", NoOperands, ImplicitThrows.ThrowBodies.Body(Const(1), [0x1A])), new("atomic", NoOperands, atomic), new("later", NoOperands, atomic),
        };

        var failure = Assert.Throws<InvalidOperationException>(
            () => Instrumenter(WasmTarget.Wasm32).Instrument(functions, Imports, Check));

        Assert.StartsWith("The accesses of function atomic cannot be checked:", failure.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidDataException>(failure.InnerException);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        var scanner = new MemoryAccessScanner();
        var builder = new CheckedAccessFunctionBuilder(new GeneratedFunctionWriterFactory(), layouts);
        Assert.Throws<ArgumentNullException>(() => new MemoryAccessInstrumenter(null!, builder, layouts));
        Assert.Throws<ArgumentNullException>(() => new MemoryAccessInstrumenter(scanner, null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new MemoryAccessInstrumenter(scanner, builder, null!));
        Assert.Throws<ArgumentNullException>(() => new MemoryAccessInstrumenter(scanner, builder, layouts).Instrument(null!, 0, 0));
    }

    private static Instruction Named(string name) => All.Single(instruction => instruction.Name == name);

    // A store writes its value at the address; a load's result is stored whole at To, so that memory shows it.
    private static byte[] Body(Instruction instruction, uint offset, bool is64, long from = From)
    {
        var loads = instruction.Result != CliValueKind.Void;
        return ImplicitThrows.ThrowBodies.Body(
            loads ? Address(is64, To) : [],
            Address(is64, from),
            Value(instruction.Value),
            At(instruction, offset),
            loads ? At(StoreOf(instruction.Result), 0) : []);
    }

    private static MemoryAccessInstrumenter Instrumenter(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(target == WasmTarget.Wasm64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32);
        return new(new MemoryAccessScanner(), new CheckedAccessFunctionBuilder(new GeneratedFunctionWriterFactory(), layouts), layouts);
    }

    // Memory before a program runs: each byte of the first page is its address, mixed.
    private static string Initial() =>
        Convert.ToHexStringLower([.. Enumerable.Range(0, 1024).Select(static index => (byte)(index * 167 + 13))]);

    private static Outcome[] Run(WasmTarget target, bool instrument, byte[][] bodies, bool stops = false)
    {
        var functions = bodies.Select(static (body, index) => new WasmFunctionDefinition("run" + index, NoOperands, body)).ToList();
        if (instrument) Instrumenter(target).Instrument(functions, Imports, Check);
        var module = WasmModuleBuilderFactory.Create().Build(
            [new("test", "check", WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.NativeInt))],
            "runtime",
            "memory",
            functions,
            [.. bodies.Select(static (_, index) => new WasmExport("run" + index, Imports + index))],
            [],
            target: target);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, module);
            var start = new ProcessStartInfo("node") { RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add("-e");
            start.ArgumentList.Add("""
                const [path, count, is64, stops] = [process.argv[1], +process.argv[2], process.argv[3] === 'True', process.argv[4] === 'True'];
                const memory = new WebAssembly.Memory(is64 ? { initial: 1n, address: 'i64' } : { initial: 1, maximum: 65535 });
                const bytes = new Uint8Array(memory.buffer);
                let checks;
                const check = (address, size) => {
                  checks.push(is64 ? [Number(BigInt.asUintN(64, address)), Number(size)] : [address >>> 0, size >>> 0]);
                  if (stops) throw new RangeError('stopped');
                };
                const module = new WebAssembly.Module(require('node:fs').readFileSync(path));
                const { exports } = new WebAssembly.Instance(module, { test: { check }, runtime: { memory } });
                const out = [];
                for (let index = 0; index < count; index++) {
                  for (let at = 0; at < 1024; at++) bytes[at] = at * 167 + 13;
                  checks = [];
                  let ends = 'returned';
                  try { exports['run' + index](); } catch (e) {
                    ends = e instanceof RangeError ? e.message : e instanceof WebAssembly.RuntimeError ? 'trapped ' + e.message : String(e);
                  }
                  out.push({ Ends: ends, Checks: checks, Memory: Buffer.from(bytes.slice(0, 1024)).toString('hex') });
                }
                console.log(JSON.stringify(out));
                """);
            start.ArgumentList.Add(path);
            start.ArgumentList.Add(bodies.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            start.ArgumentList.Add((target == WasmTarget.Wasm64).ToString());
            start.ArgumentList.Add(stops.ToString());
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, errors.Result);
            return JsonSerializer.Deserialize<Outcome[]>(output)!;
        }
        finally
        {
            File.Delete(path);
        }
    }
}
