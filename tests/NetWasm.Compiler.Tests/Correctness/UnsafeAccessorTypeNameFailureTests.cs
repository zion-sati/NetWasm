// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// UnsafeAccessorTypeAttribute names the CLR cannot read or load (unsafeaccessors.cpp,
// ProcessUnsafeAccessorTypeAttributes): a null name fails as the attribute blob's bad format
// (COMException 0x801311C2) and an assembly the program lacks as FileNotFoundException, each at its position among
// the other names' failures, at the call. Every scenario returns 1 when it behaves as desktop .NET 11 does, at every
// preset.
public sealed class UnsafeAccessorTypeNameFailureTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string, FinalWasmOptimization> Cases
    {
        get
        {
            var data = new TheoryData<string, FinalWasmOptimization>();
            foreach (var (name, _) in Programs)
            {
                foreach (var optimization in new[]
                {
                    FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                    FinalWasmOptimization.O3, FinalWasmOptimization.Oz,
                })
                {
                    data.Add(name, optimization);
                }
            }
            return data;
        }
    }

    // A name qualified with the program's own assembly names it as desktop's oracle build is named; NetWasm's build
    // of the same source takes that name as its own, as an application's assembly keeps one name on both.
    [Theory]
    [MemberData(nameof(Cases))]
    public void UnreadableAndUnloadableNamesFailAsDesktopDoes(string name, FinalWasmOptimization optimization)
    {
        var (source, count) = Programs[name];
        var fixture = "UnsafeAccessorNameFailure" + name + optimization;
        runner.Run(new(fixture, "UnsafeAccessorNameFailure", Prelude + source
            .Replace("{Self}", fixture + ".Desktop", StringComparison.Ordinal)
            .Replace("{SELF}", (fixture + ".Desktop").ToUpperInvariant(), StringComparison.Ordinal),
            [.. Enumerable.Range(0, count)])
        {
            AllowUnsafe = true,
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
            ReferenceAssemblyAliases = ImmutableDictionary<string, string>.Empty
                .Add(fixture + ".Desktop", fixture + ".NetWasm"),
        });
    }

    private const string Prelude = """
        using System;
        using System.IO;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Text;
        namespace UnsafeAccessorNameFailure;

        public sealed class Target
        {
            private Target() { }
            private int M(Target t) => 3;
            private int N() => 7;
            private int Length(StringBuilder text) => text.Length + 40;
            private object _field = new();
        }
        public struct S1 { public int V; }

        public static partial class EntryPoint
        {
            public static int Trace() => 0;

            [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
            private static extern Target NewTarget();

            // 1 when the action throws exactly T; otherwise 2, or a value that names the exception thrown instead.
            private static int Throws<T>(Action action) where T : Exception
            {
                try
                {
                    action();
                    return 2;
                }
                catch (Exception exception) when (exception.GetType() == typeof(T))
                {
                    return 1;
                }
                catch (Exception exception)
                {
                    return Code(exception);
                }
            }

            // 1 when the action throws a COMException with the attribute blob's bad-format HRESULT and desktop's
            // message for it.
            private static int ThrowsBadBlob(Action action)
            {
                try
                {
                    action();
                    return 2;
                }
                catch (COMException exception) when (exception.GetType() == typeof(COMException))
                {
                    if (exception.HResult != unchecked((int)0x801311C2)) return 30;
                    return exception.Message == "Known custom attribute blob has bad format. (0x801311C2)" ? 1 : 31;
                }
                catch (Exception exception)
                {
                    return Code(exception);
                }
            }

            private static int Code(Exception exception) => exception switch
            {
                InvalidCastException => 11,
                NotSupportedException => 12,
                BadImageFormatException => 13,
                TypeLoadException => 14,
                MissingMethodException => 16,
                ArgumentException => 15,
                InvalidProgramException => 17,
                NullReferenceException => 18,
                FileNotFoundException => 20,
                COMException => 21,
                OverflowException => 22,
                InvalidOperationException => 23,
                _ => 19,
            };

            private static int Returns(int expected, Func<int> call)
            {
                try
                {
                    return call() == expected ? 1 : 3;
                }
                catch (Exception exception)
                {
                    return Code(exception);
                }
            }
        }
        """;

    private static readonly Dictionary<string, (string Source, int Inputs)> Programs = new()
    {
        ["NullName"] = ("""
            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int NullParameter(Target t, [UnsafeAccessorType(null!)] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType(null!)]
                private static extern object NullReturn();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "NoSuch")]
                private static extern int NullWithoutTarget(Target t, [UnsafeAccessorType(null!)] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int NullThenTypeLoad(Target t, [UnsafeAccessorType(null!)] object a,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Nope")] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int TypeLoadThenNull(Target t,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Nope")] object a, [UnsafeAccessorType(null!)] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int NullThenValueType(Target t, [UnsafeAccessorType(null!)] object a,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.S1")] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int ValueTypeThenNull(Target t,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.S1")] object a, [UnsafeAccessorType(null!)] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int NullThenUnknownAssembly(Target t, [UnsafeAccessorType(null!)] object a,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, NoSuchAssembly")] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int UnknownAssemblyThenNull(Target t,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, NoSuchAssembly")] object a,
                    [UnsafeAccessorType(null!)] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UnsafeAccessorNameFailure.Target")]
                private static extern object NullOnConstructorParameter([UnsafeAccessorType(null!)] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_field")]
                private static extern ref object NullOnFieldOwner([UnsafeAccessorType(null!)] object t);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M")]
                private static extern int Translated(Target t, [UnsafeAccessorType("UnsafeAccessorNameFailure.Target")] object a);

                public static int Run(int input)
                {
                    var t = NewTarget();
                    return input switch
                    {
                        0 => ThrowsBadBlob(() => NullParameter(t, t)),
                        1 => ThrowsBadBlob(() => NullReturn()),
                        2 => ThrowsBadBlob(() => NullWithoutTarget(t, t)),
                        3 => ThrowsBadBlob(() => NullThenTypeLoad(t, t, t)),
                        4 => Throws<TypeLoadException>(() => TypeLoadThenNull(t, t, t)),
                        5 => ThrowsBadBlob(() => NullThenValueType(t, t, t)),
                        6 => Throws<NotSupportedException>(() => ValueTypeThenNull(t, t, t)),
                        7 => ThrowsBadBlob(() => NullThenUnknownAssembly(t, t, t)),
                        8 => Throws<FileNotFoundException>(() => UnknownAssemblyThenNull(t, t, t)),
                        9 => ThrowsBadBlob(() => NullOnConstructorParameter(t)),
                        10 => ThrowsBadBlob(() => NullOnFieldOwner(t)),
                        // The failure is the accessor's alone: one beside it still binds.
                        _ => ThrowsBadBlob(() => NullParameter(t, t)) == 1 ? Returns(3, () => Translated(t, t)) : 4,
                    };
                }
            }
            """, 12),
        ["UnknownAssembly"] = ("""
            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UnsafeAccessorNameFailure.Target, NoSuchAssembly")]
                private static extern object UnknownAssembly();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "N")]
                private static extern int UnknownThenTypeLoad(
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, NoSuchAssembly")] object t,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Nope")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "N")]
                private static extern int TypeLoadThenUnknown(
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Nope")] object t,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, NoSuchAssembly")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "N")]
                private static extern int UnknownThenValueType(
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, NoSuchAssembly")] object t,
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.S1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UnsafeAccessorNameFailure.Nope, {Self}")]
                private static extern object MissingTypeInKnownAssembly();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "N")]
                private static extern int SelfQualified([UnsafeAccessorType("UnsafeAccessorNameFailure.Target, {Self}")] object t);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "N")]
                private static extern int SelfQualifiedInOtherCase(
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, {SELF}")] object t);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "N")]
                private static extern int SelfQualifiedNeutral(
                    [UnsafeAccessorType("UnsafeAccessorNameFailure.Target, {Self}, Culture=neutral, PublicKeyToken=null")] object t);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Length")]
                private static extern int CoreLibraryByItsDesktopName(Target t,
                    [UnsafeAccessorType("System.Text.StringBuilder, System.Private.CoreLib")] object text);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("System.Nope, System.Private.CoreLib")]
                private static extern object MissingTypeInCoreLibrary();
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Length")]
                private static extern int KnownTypeInUnknownAssembly(Target t,
                    [UnsafeAccessorType("System.Text.StringBuilder, NoSuchAssembly")] object text);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UnsafeAccessorNameFailure.Target, ")]
                private static extern object EmptyAssemblyName();
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                [return: UnsafeAccessorType("UnsafeAccessorNameFailure.Target[], NoSuchAssembly")]
                private static extern object UnknownAssemblyOfAnArray();

                public static int Run(int input)
                {
                    var t = NewTarget();
                    var text = new StringBuilder("ab");
                    return input switch
                    {
                        0 => Throws<FileNotFoundException>(() => UnknownAssembly()),
                        1 => Throws<FileNotFoundException>(() => UnknownThenTypeLoad(t, t)),
                        2 => Throws<TypeLoadException>(() => TypeLoadThenUnknown(t, t)),
                        3 => Throws<FileNotFoundException>(() => UnknownThenValueType(t, t)),
                        4 => Throws<TypeLoadException>(() => MissingTypeInKnownAssembly()),
                        5 => Returns(7, () => SelfQualified(t)),
                        6 => Returns(7, () => SelfQualifiedInOtherCase(t)),
                        7 => Returns(7, () => SelfQualifiedNeutral(t)),
                        8 => Returns(42, () => CoreLibraryByItsDesktopName(t, text)),
                        9 => Throws<TypeLoadException>(() => MissingTypeInCoreLibrary()),
                        10 => Throws<FileNotFoundException>(() => KnownTypeInUnknownAssembly(t, text)),
                        11 => Throws<ArgumentException>(() => EmptyAssemblyName()),
                        _ => Throws<FileNotFoundException>(() => UnknownAssemblyOfAnArray()),
                    };
                }
            }
            """, 13),
    };
}
