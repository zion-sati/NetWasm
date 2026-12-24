// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A preinitialized static starts out holding a string literal's address in the static data, written by no store and
// no barrier: collections before and after a runtime write of a new object into it keep the literal and then the
// object, under every collector.
public sealed class StaticPreinitializationGcTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData("Release-Wasm32-Direct-Linked")]
    [InlineData("Release-Wasm64-Direct-Linked")]
    public void PreinitializedLiteralRootsSurviveCollections(string cell) =>
        runner.Run(new("PreinitializedRoots", "PreinitializedRoots", Source, [0, 3])
        {
            ExpectedReturnValue = 42,
            Optimization = FinalWasmOptimization.O3,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        namespace PreinitializedRoots;

        public static class Names
        {
            public static string Greeting = "Hello, static data";
            public static object Boxed = "Boxed literal";
            public static int Count = 3;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int rounds)
            {
                var kept = new object[64];
                for (var i = 0; i < 2000 + rounds; i++) kept[i & 63] = new string('x', i & 31);
                GC.Collect();
                if (!ReferenceEquals(Names.Greeting, "Hello, static data") || Names.Greeting.Length != 18) return 1;
                if (Names.Boxed is not string boxed || !ReferenceEquals(boxed, "Boxed literal")) return 2;
                Names.Greeting = new string('y', Names.Count + rounds);
                for (var i = 0; i < 2000; i++) kept[i & 63] = new int[i & 15];
                GC.Collect();
                return Names.Greeting.Length == Names.Count + rounds && Names.Greeting[0] == 'y' ? 42 : 3;
            }
        }
        """;
}
