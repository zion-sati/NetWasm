// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// An edit that adds something moves the numbers of what comes after it: types, addresses, table slots and trace symbols. The
// methods it does not touch are kept and take the new numbers, and every file of the output is a clean compile's. Every compile
// verifies too, so a kept method is also emitted and compared.
public sealed class RenumberedUnitTests
{
    // Every kind of number a body can hold. The holes are where the edits add.
    private static string Program(string types = "", string members = "", string body = "", string first = "") => $$"""
        using System;
        using System.Collections.Generic;
        {{types}}
        public interface IShape { int Area(); }
        public abstract class Shape : IShape { public static int Made; protected Shape() { Made++; } public abstract int Area(); }
        public class Square(int side) : Shape { public override int Area() => side * side; }
        public sealed class Tile(int side) : Square(side) { public override int Area() => base.Area() + 1; }
        public sealed class Disc(int r) : Shape { public override int Area() => 3 * r * r; }
        public enum Color { Red, Green }
        public sealed class Resource { public static int Ended; ~Resource() { Ended++; } }
        public static class Late { public static readonly string Name = new string('n', 3); static Late() { Shape.Made += Name.Length; } }

        public static class EntryPoint
        {
            {{members}}
            public static int Run(int input)
            {
                {{first}}
                var total = Sum(new List<IShape> { new Square(input), new Tile(2), new Disc(input) }) + Kind(new Tile(1)) + Kind("text");
                total += Guarded(input) + Text(input).Length + Late.Name.Length + Shape.Made + Resource.Ended;
                Func<int, int> twice = Twice;
                Func<int, int> more = value => value + total;
                _ = new Resource();
                total += twice(input) + more(1) + (Color.Green.ToString() + typeof(Disc).Name).Length + new int[input + 1, 2].Length;
                {{body}}
                return total;
            }

            private static int Sum(List<IShape> shapes)
            {
                var total = 0;
                foreach (var shape in shapes) total += shape.Area();
                return total;
            }

            private static int Kind(object value) => value switch { Tile => 1, Square => 2, Disc => 3, string text => text.Length, _ => 9 };

            private static int Twice(int value) => value * 2;

            private static int Guarded(int input)
            {
                try
                {
                    return input > 50 ? throw new ArgumentException("large") : checked(input * 1000);
                }
                catch (ArgumentException exception) when (exception.Message.Length > 2)
                {
                    return exception.StackTrace?.Length ?? 0;
                }
                catch (OverflowException)
                {
                    return -1;
                }
                finally
                {
                    Shape.Made++;
                }
            }

            private static string Text(int input) => input > 100 ? throw new InvalidOperationException("big") : "small:" + input;
        }
        """;

    // Classes used one by one: enough of them to move type numbers over the values where a constant gets longer.
    private static string Classes(int count) => string.Concat(Enumerable.Range(0, count).Select(index =>
        $"public sealed class A{index} : Shape {{ public override int Area() => {index}; }}\n"));

    private static string Uses(int count) => string.Concat(Enumerable.Range(0, count).Select(index => $"total += new A{index}().Area();\n"));

    public static TheoryData<WasmTarget, bool> Builds => new()
    {
        { WasmTarget.Wasm32, false }, { WasmTarget.Wasm32, true }, { WasmTarget.Wasm64, false }, { WasmTarget.Wasm64, true },
    };

    [Theory]
    [MemberData(nameof(Builds))]
    public void KeptMethodsTakeTheNumbersOfTheEditedProgram(WasmTarget target, bool stackTrace)
    {
        using var assets = TestAssets.Create();

        var kept = Edited(assets, source => assets.CompileSourceWithPortablePdb("Renumbered", source), target, stackTrace,
            [
                ("cold", Program()),
                ("type", Program(types: Classes(1), body: Uses(1))),
                ("types", Program(types: Classes(70), body: Uses(70))),
                // The strings and statics after it move over the 8 KB and the 1 MB.
                ("string", Program(first: $"var total0 = \"{new string('a', 9000)}\".Length + input; if (total0 < 0) return total0;")),
                ("long string", Program(first: $"var total0 = \"{new string('a', 600_000)}\".Length + input; if (total0 < 0) return total0;")),
                ("static", Program(members: "public static long Extra;", body: "Extra += total; total += (int)Extra;")),
                ("delegate", Program(members: "private static int Thrice(int value) => value * 3;", first: "Func<int, int> thrice = Thrice; input += thrice(input);")),
                ("handler", Program(body: "try { total = checked(total * input); } catch (OverflowException) { total = 0; } finally { Shape.Made--; }")),
                ("array", Program(body: "total += new long[2, 3, input + 1].Length;")),
                ("line", Program(members: "\n\n\n")),
                ("back", Program()),
            ]);
        // Every edit keeps the library's methods, and these move numbers they hold. Names of the lines of code move only with stack traces.
        var told = string.Join(", ", kept.Select(static step => $"{step.Key} {step.Value}"));
        Assert.True(kept.Where(static step => step.Key != "cold").All(static step => step.Value.Restored > 400), told);
        string[] moving = ["type", "types", "static", "delegate", "handler", "array"];
        Assert.True(moving.All(step => kept[step].Renumbered > 0), told);
        Assert.True(!stackTrace || kept["type"].Renumbered > 100 && kept["string"].Renumbered > 100, told);
    }

    // The library's methods read none of those plans, so an edit that moves the program's own methods keeps them.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void MethodsThatReadNoPlanAreKeptWhenThePlansNameOtherMethods(WasmTarget target)
    {
        using var assets = TestAssets.Create();

        var kept = Edited(assets, source => assets.CompileOptimizedUnsafeSource("Planned", source), target, stackTrace: false,
            [
                ("cold", PlanNamedProgram.Source()),
                ("type", PlanNamedProgram.Source(Classes(1), Uses(1))),
                ("back", PlanNamedProgram.Source()),
            ]);

        // The methods the way back keeps hold the first compile's numbers again.
        Assert.True(kept["type"] is { Restored: > 1000, Renumbered: > 0 } && kept["back"].Restored > 1000,
            string.Join(", ", kept.Select(static step => $"{step.Key} {step.Value}")));
    }

    // Compiles each step twice, clean and with the units of the one before, and tells how many methods each step kept.
    private static Dictionary<string, (int Restored, int Renumbered)> Edited(TestAssets assets, Func<string, string> build,
        WasmTarget target, bool stackTrace, IEnumerable<(string Step, string Source)> steps)
    {
        const string Name = "renumbered";
        var memory = new UnitStoreMemory();
        var kept = new Dictionary<string, (int Restored, int Renumbered)>();
        foreach (var (step, source) in steps)
        {
            var options = new CompilerOptions(build(source), [assets.CoreLib], "EntryPoint", "Run", [],
                Target: target, EmitStackTrace: stackTrace, Optimization: FinalWasmOptimization.O0);
            var clean = Compile(null, options);
            var again = Compile(memory, options with { IntermediateOutputPath = Name, CompiledUnits = true, VerifyCompiledUnits = true });

            Assert.True(clean.ApplicationModule.AsSpan().SequenceEqual(again.ApplicationModule), $"{step}: the module differs from a clean compile's");
            Assert.Equal(clean.StaticDataEnd, again.StaticDataEnd);
            Assert.Equal(clean.TypeSymbols?.Bytes, again.TypeSymbols?.Bytes);
            Assert.Equal(clean.MethodSymbols?.Bytes, again.MethodSymbols?.Bytes);
            var counts = Regex.Match(memory.Summary(Name)!, @"^restored (\d+) renumbered (\d+)");
            kept[step] = (int.Parse(counts.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(counts.Groups[2].Value, CultureInfo.InvariantCulture));
            Assert.Matches("(?m)^not renumbered: *$", memory.Summary(Name)!);
        }
        return kept;
    }

    private static ModuleCompilationResult Compile(UnitStoreMemory? memory, CompilerOptions options)
    {
        var services = new ServiceCollection().AddNetWasmCompiler();
        if (memory is not null) services.UseUnitMemory(memory);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}
