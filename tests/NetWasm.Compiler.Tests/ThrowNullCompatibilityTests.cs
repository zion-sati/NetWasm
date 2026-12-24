// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests;

// Throwing a null reference throws NullReferenceException, from a method that may also throw a real exception and
// from a finally block that replaces the exception it runs for. Compared with desktop .NET.
public sealed class ThrowNullCompatibilityTests(CorrectnessTestRunner runner)
{
    internal const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace ThrowNullFixture;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Throw(Exception? error) => throw error!;

            private static int Caught(Exception? error)
            {
                try
                {
                    Throw(error);
                    return 0;
                }
                catch (NullReferenceException)
                {
                    return 1;
                }
                catch (InvalidOperationException)
                {
                    return 2;
                }
            }

            private static int Replaced(Exception? error)
            {
                try
                {
                    try
                    {
                        throw new InvalidOperationException();
                    }
                    finally
                    {
                        Throw(error);
                    }
                }
                catch (NullReferenceException)
                {
                    return 3;
                }
                catch (InvalidOperationException)
                {
                    return 4;
                }
            }

            public static int Run(int input)
            {
                if (Caught(null) != 1) return 10;
                if (Caught(new InvalidOperationException()) != 2) return 11;
                if (Replaced(null) != 3) return 12;
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked", FinalWasmOptimization.O0)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    public void ThrowingNullThrowsNullReferenceException(string cell, FinalWasmOptimization optimization)
    {
        var fixture = new CorpusFixture("ThrowNullFixture", "ThrowNullFixture", Source, [41])
        {
            CaseId = "exceptions.throw-null",
            ExpectedReturnValue = 42,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            ExposesLegacyTrace = false,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare throwing a null reference against the desktop runtime.",
            Optimization = optimization,
        };
        runner.Run(fixture);
    }
}
