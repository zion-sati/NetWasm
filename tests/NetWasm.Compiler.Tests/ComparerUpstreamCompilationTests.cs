// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The default equality comparers and comparers for each kind of T (IEquatable, string, enum, nullable, IComparable,
// object), their non-generic interfaces and messages, Create, ReferenceEqualityComparer, the string comparers
// collections keep (including after an ignore-case dictionary grows), and IndexOf through the comparers. Every
// expected value is what desktop .NET 11 returns for the same source (it returns 42 there).
public sealed class ComparerUpstreamCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void BehavesAsDesktopDoes(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var result = executor.Execute(new CompilationScenario(
            "ComparerUpstream", Source, "ComparerUpstream.EntryPoint", optimize, target, 41, []));

        Assert.Equal(42, result);
    }

    private const string Source = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        namespace ComparerUpstream;
        public enum Color { Red, Green, Blue }
        public sealed class Box : IComparable<Box>
        {
            public int V;
            public Box(int v) => V = v;
            public int CompareTo(Box? o) => o is null ? 1 : V.CompareTo(o.V);
        }
        public static class EntryPoint
        {
            private const string Incompatible = "Type of argument is not compatible with the generic comparer.";

            private static bool Throws<T>(Action action, string message) where T : Exception
            {
                try { action(); return false; }
                catch (T e) { return e.GetType() == typeof(T) && e.Message == message; }
            }

            public static int Run(int input)
            {
                if (!EqualityComparer<int>.Default.Equals(EqualityComparer<int>.Default) || EqualityComparer<int>.Default.Equals(EqualityComparer<long>.Default)) return 1;
                if (EqualityComparer<int>.Default.GetHashCode() != EqualityComparer<int>.Default.GetHashCode()) return 2;
                IEqualityComparer ne = EqualityComparer<int>.Default;
                if (!ne.Equals(1, 1) || !ne.Equals(null, null) || ne.Equals(1, null) || ne.GetHashCode(5) != 5 || ne.GetHashCode(null!) != 0) return 3;
                if (!Throws<ArgumentException>(() => ne.Equals(1, "x"), Incompatible) || !Throws<ArgumentException>(() => ne.GetHashCode("x"), Incompatible)) return 4;
                if (!EqualityComparer<string>.Default.Equals(null, null) || EqualityComparer<string>.Default.Equals("a", null) || EqualityComparer<string>.Default.GetHashCode(null!) != 0) return 5;
                if (!EqualityComparer<Color>.Default.Equals(Color.Blue, Color.Blue) || EqualityComparer<Color>.Default.GetHashCode(Color.Blue) != 2) return 6;
                if (EqualityComparer<int?>.Default.Equals(null, 0) || EqualityComparer<int?>.Default.GetHashCode(null) != 0) return 7;
                var byLength = EqualityComparer<string>.Create((a, b) => a?.Length == b?.Length);
                if (!byLength.Equals("ab", "cd")) return 8;
                try
                {
                    _ = byLength.GetHashCode("ab");
                    return 8;
                }
                catch (NotSupportedException e) when (e.GetType() == typeof(NotSupportedException))
                {
                }
                if (!Throws<ArgumentNullException>(() => EqualityComparer<string>.Create(null!), "Value cannot be null. (Parameter 'equals')")) return 9;
                if (EqualityComparer<string>.Create((a, b) => true, s => 7).GetHashCode("q") != 7) return 10;
                var byKey = EqualityComparer<string>.Create(s => s!.Length);
                if (!byKey.Equals("ab", "cd") || byKey.GetHashCode("ab") != 2.GetHashCode()) return 11;
                IComparer nc = Comparer<int>.Default;
                if (nc.Compare(1, 2) != -1 || nc.Compare(null, 1) != -1 || nc.Compare(1, null) != 1 || nc.Compare(null, null) != 0) return 12;
                if (!Throws<ArgumentException>(() => nc.Compare(1, "x"), Incompatible) || !Throws<ArgumentException>(() => nc.Compare("x", "y"), Incompatible)) return 13;
                if (Comparer<Color>.Default.Compare(Color.Blue, Color.Red) != 1 || Comparer<int?>.Default.Compare(null, 1) != -1 || Comparer<int?>.Default.Compare(2, 1) != 1) return 14;
                if (Comparer<Box>.Default.Compare(null, new Box(1)) != -1 || Comparer<Box>.Default.Compare(new Box(3), new Box(1)) != 1 || Comparer<object>.Default.Compare(null, null) != 0) return 15;
                if (Comparer<int>.Create((a, b) => b - a).Compare(1, 2) != 1) return 16;
                if (!Throws<ArgumentNullException>(() => Comparer<int>.Create(null!), "Value cannot be null. (Parameter 'comparison')")) return 17;
                if (!Comparer<int>.Default.Equals(Comparer<int>.Default) || Comparer<int>.Default.Equals(Comparer<long>.Default)) return 18;
                if (!Throws<ArgumentException>(() => Comparer<object>.Default.Compare(new object(), new object()), "At least one object must implement IComparable.")) return 19;
                if (!ReferenceEqualityComparer.Instance.Equals("a", "a") || ReferenceEqualityComparer.Instance.Equals(new Box(1), new Box(1)) || ReferenceEqualityComparer.Instance.GetHashCode(null) != 0) return 20;
                var set = new HashSet<string>(StringComparer.Ordinal) { "a", "b" };
                if (!set.Contains("a") || set.Comparer != StringComparer.Ordinal) return 21;
                if (new Dictionary<string, int>().Comparer != EqualityComparer<string>.Default || new Dictionary<string, int>(StringComparer.Ordinal).Comparer != StringComparer.Ordinal) return 22;
                var big = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < 200; i++) big["K" + i] = i;
                if (big["k150"] != 150 || big.Comparer != StringComparer.OrdinalIgnoreCase) return 23;
                if (Array.IndexOf(new[] { Color.Red, Color.Blue }, Color.Blue) != 1 || Array.LastIndexOf(new int?[] { 1, null, 1 }, null) != 1) return 24;
                if (Array.IndexOf(new object[] { 1, "x", null! }, null) != 2) return 25;
                return input + 1;
            }
        }
        """;
}
