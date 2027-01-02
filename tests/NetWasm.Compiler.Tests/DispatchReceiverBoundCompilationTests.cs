// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// MoveNext and Dispose are declared on IEnumerator and IDisposable, so every
// enumerator and disposable in a program could receive them. Receiver flow
// follows each foreach's enumerator from the GetEnumerator call that made it:
// iterating ints never dispatches to a string enumerator, and its dispatch code
// does not test for one. (The enumerator local's declared type bounds nothing:
// code that re-types memory can put another type's object behind it.) The loops are
// in methods that aren't inlined, as each would be one with its iterator there.
public sealed class DispatchReceiverBoundCompilationTests
{
    private const string Source = """
        public static class EntryPoint
        {
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int Sum(System.Collections.Generic.IEnumerable<int> values)
            {
                var sum = 0;
                foreach (var value in values) sum += value;
                return sum;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static int Length(System.Collections.Generic.IEnumerable<string> values)
            {
                var length = 0;
                foreach (var value in values) length += value.Length;
                return length;
            }

            private static System.Collections.Generic.IEnumerable<int> Numbers(int count)
            {
                for (var index = 0; index < count; index++) yield return index;
            }

            private static System.Collections.Generic.IEnumerable<string> Words(int count)
            {
                for (var index = 0; index < count; index++) yield return new string('w', index + 1);
            }

            public static int Run(int input) =>
                Sum(Numbers(input + 3)) * 1000 + Sum(new System.Collections.Generic.List<int> { 1, 2, input }) * 100 +
                Length(Words(input + 2)) * 10 + Length(new[] { "a", "bc" }) +
                Length(new System.Collections.Generic.List<string> { "def", "g" });
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    public void ForeachDispatchesOnlyToEnumeratorsOfItsElementType(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DispatchReceiverBounds", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        // The calls on the lists' and arrays' enumerators stay dispatched; those on the iterators may all be direct.
        var elements = result.Program.DispatchCallSites.Values
            .Where(static site => site.Declaration.Definition.Name is "MoveNext" or "Dispose")
            .Select(static site => (site.Key, Elements: string.Join(" and ", site.Targets.Select(ElementOf).OfType<string>().Distinct().Order())))
            .ToArray();
        Assert.Contains(elements, static site => site.Elements == "int");
        Assert.Contains(elements, static site => site.Elements == "string");
        Assert.DoesNotContain(elements, static site => site.Elements == "int and string");

        // As desktop .NET computes them.
        foreach (var (input, expected) in new[] { (0, 3337), (1, 6467), (7, 46457) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // What the enumerator a call can reach gives, or null for any other object.
    private static string? ElementOf(DispatchTargetModel target) => target.ReceiverType.CanonicalName switch
    {
        var name when name.Contains("<Numbers>", StringComparison.Ordinal) || name.EndsWith("Enumerator<primitive:i4>", StringComparison.Ordinal) ||
            name.EndsWith("Enumerator`1<primitive:i4>", StringComparison.Ordinal) => "int",
        var name when name.Contains("<Words>", StringComparison.Ordinal) || name.EndsWith("Enumerator<primitive:string>", StringComparison.Ordinal) ||
            name.EndsWith("Enumerator`1<primitive:string>", StringComparison.Ordinal) => "string",
        _ => null,
    };
}
