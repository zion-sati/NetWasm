// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests;

// A derived class's finalizer runs before its base class's, and a finalizer that throws and catches its own exception
// keeps neither its base class's finalizer nor another object's from running. Compared with desktop .NET.
public sealed class FinalizerOrderCompatibilityTests(CorrectnessTestRunner runner)
{
    internal const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace FinalizerOrderFixture;

        public class Base
        {
            public static int Trace;

            ~Base() => Trace = Trace * 10 + 1;
        }

        public sealed class Derived : Base
        {
            ~Derived() => Trace = Trace * 10 + 2;
        }

        public class CountedBase
        {
            public static int Runs;

            ~CountedBase() => Runs++;
        }

        public sealed class Throwing : CountedBase
        {
            public static int Caught;

            ~Throwing()
            {
                try
                {
                    throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    Caught++;
                }
            }
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void CreateDerived() => _ = new Derived();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void CreateThrowing(int count)
            {
                for (var index = 0; index < count; index++)
                {
                    _ = new Throwing();
                }
            }

            private static void CollectAndFinalize()
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            public static int Run(int input)
            {
                CreateDerived();
                CollectAndFinalize();
                if (Base.Trace != 21) return Base.Trace;
                CreateThrowing(5);
                CollectAndFinalize();
                if (Throwing.Caught != 5) return 100 + Throwing.Caught;
                if (CountedBase.Runs != 5) return 200 + CountedBase.Runs;
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked", FinalWasmOptimization.O0)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    public void FinalizersRunDerivedFirstAndAfterOneThatThrew(string cell, FinalWasmOptimization optimization)
    {
        var fixture = new CorpusFixture("FinalizerOrderFixture", "FinalizerOrderFixture", Source, [41])
        {
            CaseId = "gc.finalizer-order",
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            ExposesLegacyTrace = false,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare the order of finalizers, and those after one that threw, against the desktop runtime.",
            Optimization = optimization,
        };
        runner.Run(fixture);
    }
}
