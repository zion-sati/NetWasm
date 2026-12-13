// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A vector lane stored with a conditional value is rewritten at the store, so whatever one arm of the join writes to the
// vector before the store is in the value the store reads: each way an arm can write the vector (the whole vector, another
// lane, through an escaped address or an alias, in the value stored, or the same lane), for `v.X = a`, for C#'s
// `v.Y += a`, for a deconstruction's last target, and for a lane address held in a by-reference local (a `ref` local,
// C#'s spill of a compound assignment's address across a switch expression and of a deconstruction's first target),
// compiled alone at every level on both targets, gives desktop .NET 11's results.
public sealed class VectorLaneJoinSoundnessCompilationTests
{
    private static readonly Dictionary<string, (string Source, (int Input, int Expected)[] Cases)> Programs = new()
    {
        // One arm stores the whole vector between the lane's address and its store.
        ["WholeStore"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? (v = new Vector3(i, seed & 7, 3)).Z + seed / (i + 1) : v.Y + i;
                    v.Y = v.Y * 0.5f + v.X;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 60), (1, 62), (5, 71), (77, 112), (255, 215), (-3, 36931), (40000, 22560)]),
        // One arm stores another lane between the lane's address and its store.
        ["OtherLane"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? (v.Z = seed / (i + 1)) + 1 : v.Y + i;
                    v.Y = v.Y * 0.5f + v.X;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 68), (1, 68), (5, 74), (77, 314), (255, 905), (-3, 218418), (40000, 133347)]),
        // One arm gives the vector's address to a call that writes it.
        ["Escaped"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float Bump(ref Vector3 v, int d)
            {
                v.Z += d;
                v.Y -= 1;
                return v.Z * 0.5f;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? Bump(ref v, seed / (i + 1)) : v.Y + i;
                    v.Y = v.Y * 0.5f + v.X;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 72), (1, 72), (5, 104), (77, 862), (255, 2731), (-3, 689648), (40000, 420977)]),
        // One arm stores through a ref local that aliases the vector.
        ["Aliased"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var alias = ref v;
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? (alias.Z = seed / (i + 1)) + alias.Y : v.Y + i;
                    v.Y = v.Y * 0.5f + v.X;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 316), (1, 316), (5, 442), (77, 2904), (255, 8981), (-3, 2241455), (40000, 1368278)]),
        // The value stored, `(v = w).Y + a` in one arm, itself replaces the vector before the store.
        ["ValueWritesVector"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                var w = new Vector3(4, seed & 15, 6);
                for (var i = 0; i < n; i++)
                {
                    v.X = (i & 1) != 0 ? (v = w).Y + seed / (i + 1) : v.Y + i;
                    v.Y = v.Y * 0.5f + v.X;
                    w.Z += 1;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 97), (1, 103), (5, 130), (77, 225), (255, 337), (-3, 37044), (40000, 22597)]),
        // `v.Y += a` reads the lane before the arms, and one arm stores that lane.
        ["CompoundSameLane"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 2) != 0 ? (v.Y = seed / (i | 1)) * 2 : v.X - i;
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, -105), (1, -69), (5, 103), (77, 3675), (255, 12463), (-3, 3232823), (40000, 1973211)]),
        // `v.Y += a` reads the lane before the arms, and one arm stores the whole vector.
        ["CompoundWholeStore"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 2) != 0 ? (v = new Vector2(i, seed & 7)).X * 2 + seed / (i | 1) : v.X - i;
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 245), (1, 259), (5, 329), (77, 1827), (255, 5509), (-3, 1354577), (40000, 826903)]),
        // `v.Y += a` reads the lane before the arms, and one arm stores another lane.
        ["CompoundOtherLane"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 2) != 0 ? (v.X = seed / (i | 1)) * 2 : v.X - i;
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, -105), (1, -91), (5, 7), (77, 2419), (255, 8331), (-3, 2171801), (40000, 1325585)]),
        // `v.Y += a` reads the lane before the arms, and one arm passes the vector's address to a call that writes both lanes.
        ["CompoundEscaped"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float Bump(ref Vector2 v, int d)
            {
                v.X += d;
                v.Y -= 1;
                return v.X * 0.5f;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 2) != 0 ? Bump(ref v, seed / (i | 1)) : v.X - i;
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, -105), (1, -55), (5, 213), (77, 5749), (255, 19421), (-3, 5020925), (40000, 3064626)]),
        // `v.Y += a` reads the lane before the arms, and one arm stores another lane through a ref local to the vector.
        ["CompoundAliased"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                ref var alias = ref v;
                for (var i = 0; i < n; i++) v.Y += (i & 2) != 0 ? (alias.X = seed / (i | 1)) + alias.Y : v.X - i;
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, -84), (1, 140), (5, 1176), (77, 20983), (255, 69980), (-3, 18008936), (40000, 10992242)]),
        // A deconstruction's last target, a lane, past an arm that stores the whole vector.
        ["DeconstructWholeStore"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                var t = 0f;
                for (var i = 0; i < n; i++)
                {
                    (t, v.Y) = (v.X + t, (i & 1) != 0 ? (v = new Vector3(i, seed & 7, 3)).Z + seed / (i + 1) : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5 + t);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 117), (1, 119), (5, 132), (77, 464), (255, 1281), (-3, 301836), (40000, 184282)]),
        // A deconstruction's last target, a lane, past an arm that stores another lane.
        ["DeconstructOtherLane"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                var t = 0f;
                for (var i = 0; i < n; i++)
                {
                    (t, v.Y) = (v.X + t, (i & 1) != 0 ? (v.Z = seed / (i + 1)) + 1 : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5 + t);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 78), (1, 80), (5, 100), (77, 619), (255, 1898), (-3, 472152), (40000, 288226)]),
        // A deconstruction's last target, a lane, past an arm that passes the vector's address to a call that writes two other lanes.
        ["DeconstructEscaped"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float Bump(ref Vector3 v, int d)
            {
                v.Z += d;
                v.X -= 1;
                return v.Z * 0.5f;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                var t = 0f;
                for (var i = 0; i < n; i++)
                {
                    (t, v.Y) = (v.X + t, (i & 1) != 0 ? Bump(ref v, seed / (i + 1)) : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5 + t);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 84), (1, 86), (5, 135), (77, 1226), (255, 3916), (-3, 992363), (40000, 605754)]),
        // A deconstruction's last target, a lane, past an arm that stores another lane through a ref local to the vector.
        ["DeconstructAliased"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                var t = 0f;
                ref var alias = ref v;
                for (var i = 0; i < n; i++)
                {
                    (t, v.Y) = (v.X + t, (i & 1) != 0 ? (alias.Z = seed / (i + 1)) + alias.X : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5 + t);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 284), (1, 316), (5, 573), (77, 5483), (255, 17608), (-3, 4468816), (40000, 2727801)]),
        // A lane stored through a ref local to it past an arm that stores the whole vector.
        ["HolderWholeStore"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var x = ref v.X;
                for (var i = 0; i < n; i++)
                {
                    x = (i & 1) != 0 ? (v = new Vector3(i, seed & 7, 3)).Z + seed / (i + 1) : x * 0.5f + v.Y + i;
                    v.Y = v.Y * 0.5f + x;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 66), (1, 68), (5, 77), (77, 136), (255, 283), (-3, 53319), (40000, 32566)]),
        // A lane stored through a ref local to it past an arm that stores another lane.
        ["HolderOtherLane"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var x = ref v.X;
                for (var i = 0; i < n; i++)
                {
                    x = (i & 1) != 0 ? (v.Z = seed / (i + 1)) + x : v.Y + i;
                    v.Y = v.Y * 0.5f + x;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 203), (1, 203), (5, 265), (77, 1561), (255, 4759), (-3, 1180030), (40000, 720354)]),
        // A lane stored through a ref local after a call, and past an arm that calls, given a ref local to another lane the call writes.
        // Desktop .NET's optimizing JIT (10 and 11) loses the call's write to v.Z here; the results are its unoptimized JIT's.
        ["HolderEscaped"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float Bump(ref float z, int d)
            {
                z += d;
                return z * 0.5f;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var x = ref v.X;
                ref var z = ref v.Z;
                for (var i = 0; i < n; i++)
                {
                    x = (i & 1) != 0 ? Bump(ref z, seed / (i + 1)) + x : v.Y + i;
                    x = Bump(ref z, i) * 0.25f + x;
                    v.Y = v.Y * 0.5f + x;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 685), (1, 685), (5, 793), (77, 2977), (255, 8368), (-3, 1988922), (40000, 1214276)]),
        // A lane stored through a ref local to it past an arm that stores another lane through a ref local to the vector.
        ["HolderAliased"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var alias = ref v;
                ref var x = ref v.X;
                for (var i = 0; i < n; i++)
                {
                    x = (i & 1) != 0 ? (alias.Z = seed / (i + 1)) * 2 + alias.X : v.Y + i;
                    v.Y = v.Y * 0.5f + x;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 203), (1, 203), (5, 327), (77, 2874), (255, 9161), (-3, 2318903), (40000, 1415505)]),
        // A lane stored through a ref local to it twice, with a store of another lane and of the whole vector between.
        ["HolderTwice"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                ref var x = ref v.X;
                for (var i = 0; i < n; i++)
                {
                    x = v.Y + i;
                    if ((i & 2) != 0) v.Z += x;
                    if ((i & 4) != 0) v = new Vector3(v.Z, i, seed & 3);
                    x = (i & 1) != 0 ? (v.Z = seed / (i + 1)) + x : x * 0.5f;
                    v.Y = v.Y * 0.5f + x;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 60), (1, 64), (5, 64), (77, 161), (255, 409), (-3, 88801), (40000, 54225)]),
        // `v.Y += a` with a switch expression's value, whose lane address C# holds in a by-reference local, past an arm that stores another lane.
        ["SwitchOtherLane"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++) v.Y += (i & 3) switch { 0 => (v.X = seed / (i | 1)) * 2, 1 => v.X, _ => -i };
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, -105), (1, -84), (5, 21), (77, 1947), (255, 6741), (-3, 1760529), (40000, 1074555)]),
        // `v.Y += a` with a switch expression's value, whose lane address C# holds in a by-reference local, past an arm that stores the whole vector.
        ["SwitchWholeStore"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector2(seed, 3);
                for (var i = 0; i < n; i++)
                {
                    v.Y += (i & 3) switch { 0 => (v = new Vector2(i, seed & 7)).X * 2 + seed / (i | 1), 1 => v.X, _ => -i };
                }
                return (int)(v.X + v.Y * 7);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 99), (1, 106), (5, 141), (77, 799), (255, 2437), (-3, 601539), (40000, 367207)]),
        // A deconstruction's first target, held in a by-reference local, and its last, past arms that store another lane and the whole vector.
        ["DeconstructFirst"] = ("""
        using System.Numerics;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lane(int seed, int n)
            {
                var v = new Vector3(seed, 1, 2);
                for (var i = 0; i < n; i++)
                {
                    (v.Z, v.Y) = ((i & 2) != 0 ? (v.X = seed / (i | 1)) + v.Z : v.X + v.Z * 0.5f,
                        (i & 1) != 0 ? (v = new Vector3(i, seed & 7, 3)).Z + seed / (i + 1) : v.Y + i);
                    v.X = v.X * 0.5f + v.Y;
                }
                return (int)(v.X * 3 + v.Y + v.Z * 5);
            }

            public static int Run(int input) => Lane(input & 0xFFFF, 9);
        }
        """,
            [(0, 115), (1, 116), (5, 125), (77, 439), (255, 1202), (-3, 283104), (40000, 172852)]),
    };

    public static TheoryData<string, WasmTarget, FinalWasmOptimization> Builds()
    {
        var builds = new TheoryData<string, WasmTarget, FinalWasmOptimization>();
        foreach (var name in Programs.Keys)
        {
            foreach (var level in Enum.GetValues<FinalWasmOptimization>())
            {
                builds.Add(name, WasmTarget.Wasm32, level);
                builds.Add(name, WasmTarget.Wasm64, level);
            }
        }
        return builds;
    }

    [Theory]
    [MemberData(nameof(Builds))]
    public void AnArmThatWritesTheVectorMatchesDesktop(string name, WasmTarget target, FinalWasmOptimization level)
    {
        var (source, cases) = Programs[name];
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"VectorLaneJoinSoundness_{name}_{target}_{level}", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: level));

        foreach (var (input, expected) in cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }
}
