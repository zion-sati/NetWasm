// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// UnsafeAccessorTypeAttribute on byref, pointer and array positions, from dotnet/runtime's
// src/tests/baseservices/compilerservices/UnsafeAccessors/UnsafeAccessorsTests.Types.cs (Verify_Type_TypeCheck,
// Verify_Type_CallInstanceMethods, Verify_Type_GetInstanceFields_NotSupported, Verify_Type_InvalidArgument), with
// the shapes those tests leave open: what the caller's location holds during and after the call, when the target
// throws, for in and ref readonly parameters, and the order of the failures desktop reports at the call. Every
// scenario returns 1 when it behaves as desktop .NET 11 does, at every preset.
public sealed class UnsafeAccessorTypeByRefTests(CorrectnessTestRunner runner)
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

    [Theory]
    [MemberData(nameof(Cases))]
    public void TranslatedPositionsBehaveAsDesktopDoes(string name, FinalWasmOptimization optimization)
    {
        var (source, count) = Programs[name];
        runner.Run(new("UnsafeAccessorByRef" + name + optimization, "UnsafeAccessorByRef", Prelude + source,
            [.. Enumerable.Range(0, count)])
        {
            AllowUnsafe = true,
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });
    }

    private const string Prelude = """
        #pragma warning disable CS8500 // C1* in the targets, as upstream declares them
        using System;
        using System.Runtime.CompilerServices;
        namespace UnsafeAccessorByRef;

        public sealed class C1
        {
            public C1(int id) => Id = id;
            public int Id { get; }
        }
        public sealed class C2 { }
        public struct S1 { public int V; }

        public static partial class EntryPoint
        {
            public static int Trace() => 0;
            public static C1? Held;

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
                    return exception switch
                    {
                        InvalidCastException => 11,
                        NotSupportedException => 12,
                        BadImageFormatException => 13,
                        TypeLoadException => 14,
                        MissingMethodException => 16,
                        ArgumentException => 15,
                        InvalidProgramException => 17,
                        NullReferenceException => 18,
                        _ => 19,
                    };
                }
            }

            private static int All(params bool[] checks)
            {
                for (var index = 0; index < checks.Length; index++)
                {
                    if (!checks[index]) return 100 + index;
                }
                return 1;
            }
        }
        """;

    private static readonly Dictionary<string, (string Source, int Inputs)> Programs = new()
    {
        ["Arguments"] = ("""
            public sealed class TargetClass
            {
                private C2 _f1;
                private TargetClass(C2 c2) => _f1 = c2;
                private TargetClass(ref C2 c2) => _f1 = c2;
                private C2 M_C1(C1 a) => _f1;
                private C2 M_RC1(ref C1 a) => _f1;
                private C2 M_RROC1(ref readonly C1 a) => _f1;
                private ref C2 M_C1_RC2(C1 a) => ref _f1;
                private void M_ByRefs(C1 c, in C1 ic, ref C1 rc, out C1 oc)
                {
                    if (ic is not null) throw new InvalidOperationException();
                    rc = c;
                    oc = c;
                }
                private int M_Replace(ref C1 a)
                {
                    var was = a;
                    a = new C1(was is null ? 100 : was.Id + 100);
                    return was is null ? -1 : was.Id;
                }
                private int M_ReplaceThenThrow(ref C1 a)
                {
                    a = new C1(200);
                    throw new InvalidOperationException();
                }
                private int M_ReplaceSeeingHeld(ref C1 a)
                {
                    var held = EntryPoint.Held is null ? -1 : EntryPoint.Held.Id;
                    a = new C1(300);
                    return held;
                }
                private int M_WriteIn(in C1 a)
                {
                    Unsafe.AsRef(in a) = new C1(400);
                    return a.Id;
                }
                private int M_WriteReadOnly(ref readonly C1 a)
                {
                    Unsafe.AsRef(in a) = new C1(600);
                    return a.Id;
                }
                private void M_Out(out C1 a) => a = new C1(500);
                private int M_Collect(ref C1 a)
                {
                    var id = a.Id;
                    var keep = new object[64];
                    for (var round = 0; round < 64; round++) keep[round] = new C1(round);
                    GC.Collect();
                    var after = a.Id;
                    a = new C1(id + after + keep.Length);
                    GC.Collect();
                    return after;
                }
            }

            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern TargetClass CreateTargetClass([UnsafeAccessorType("UnsafeAccessorByRef.C2")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
                private static extern TargetClass CreateTargetClass([UnsafeAccessorType("UnsafeAccessorByRef.C2&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2")]
                private static extern object CallM_C1(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2")]
                private static extern object CallM_RC1(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RROC1")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2")]
                private static extern object CallM_RROC1(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref readonly object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1_RC2")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2&")]
                private static extern ref object CallM_C1_RC2(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_ByRefs")]
                private static extern void CallM_ByRefs(TargetClass tgt,
                    [UnsafeAccessorType("UnsafeAccessorByRef.C1")] object c,
                    [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] in object ic,
                    [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object rc,
                    [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] out object oc);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_Replace")]
                private static extern int Replace(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_ReplaceThenThrow")]
                private static extern int ReplaceThenThrow(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_ReplaceSeeingHeld")]
                private static extern int ReplaceSeeingHeld(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_WriteIn")]
                private static extern int WriteIn(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] in object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_WriteReadOnly")]
                private static extern int WriteReadOnly(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref readonly object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_Out")]
                private static extern void Out(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] out object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_Collect")]
                private static extern int Collect(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object a);

                private static object s_held = null!;

                private sealed class Box
                {
                    public object Value = null!;
                }

                public static int Run(int input)
                {
                    var c2 = new C2();
                    var tgt = CreateTargetClass(c2);
                    object arg = new C1(input);
                    switch (input)
                    {
                        case 0:
                            return Throws<InvalidCastException>(() => CreateTargetClass(new C1(1)));
                        case 1:
                        {
                            object c1 = new C1(1);
                            var result = Throws<InvalidCastException>(() => CreateTargetClass(ref c1));
                            return result == 1 && c1 is C1 { Id: 1 } ? 1 : 2 + result;
                        }
                        case 2:
                            return All(CallM_C1(tgt, arg) == c2, CallM_RC1(tgt, ref arg) == c2,
                                CallM_RROC1(tgt, ref arg) == c2, arg is C1 { Id: 2 });
                        case 3:
                            return Throws<NotSupportedException>(() => CallM_C1_RC2(tgt, arg));
                        case 4:
                        {
                            object ic = null!;
                            object rc = null!;
                            object oc = null!;
                            CallM_ByRefs(tgt, arg, in ic, ref rc, out oc);
                            return All(ic is null, rc == arg, oc == arg);
                        }
                        case 5:
                        {
                            object byRefC2 = new C2();
                            var created = CreateTargetClass(ref byRefC2);
                            return All(byRefC2 is C2, CallM_C1(created, arg) == byRefC2);
                        }
                        case 6:
                        {
                            var before = arg;
                            return All(Replace(tgt, ref arg) == 6, arg is C1 { Id: 106 }, arg != before);
                        }
                        case 7:
                        {
                            var before = arg;
                            var result = Throws<InvalidOperationException>(() => ReplaceThenThrow(tgt, ref arg));
                            return All(result == 1, arg == before);
                        }
                        case 8:
                        {
                            var held = new C1(41);
                            Held = held;
                            s_held = held;
                            return All(ReplaceSeeingHeld(tgt, ref s_held) == 41, s_held is C1 { Id: 300 }, Held == held);
                        }
                        case 9:
                        {
                            var before = arg;
                            return All(WriteIn(tgt, in arg) == 400, arg == before);
                        }
                        case 10:
                        {
                            var before = arg;
                            return All(WriteReadOnly(tgt, in arg) == 600, arg == before);
                        }
                        case 11:
                        {
                            Out(tgt, out var written);
                            return All(written is C1 { Id: 500 });
                        }
                        case 12:
                        {
                            object written = "not a C1";
                            var result = Throws<InvalidCastException>(() => Out(tgt, out written));
                            return All(result == 1, written is "not a C1");
                        }
                        case 13:
                        {
                            object wrong = "not a C1";
                            var result = Throws<InvalidCastException>(() => Replace(tgt, ref wrong));
                            return All(result == 1, wrong is "not a C1");
                        }
                        case 14:
                        {
                            object nothing = null!;
                            return All(Replace(tgt, ref nothing) == -1, nothing is C1 { Id: 100 });
                        }
                        case 15:
                            return All(Collect(tgt, ref arg) == 15, arg is C1 { Id: 94 });
                        default:
                        {
                            // The write-back stores a young object through a byref into an older array and field.
                            var holder = new object[] { arg };
                            var box = new Box { Value = arg };
                            GC.Collect();
                            GC.Collect();
                            var element = Replace(tgt, ref holder[0]);
                            var field = Replace(tgt, ref box.Value);
                            var churn = new object[256];
                            for (var round = 0; round < churn.Length; round++) churn[round] = new C1(round);
                            GC.Collect(0);
                            return All(element == 16, holder[0] is C1 { Id: 116 }, field == 16, box.Value is C1 { Id: 116 },
                                churn[255] is C1 { Id: 255 });
                        }
                    }
                }
            }
            """, 17),
        ["Failures"] = ("""
            public sealed class TargetClass
            {
                private C2 _f1 = new();
                private readonly C2 _f2 = new();
                public static TargetClass Create() => new();
                public bool Same => _f1 == _f2;
                private C2 M_C1(C1 a) => _f1;
                private C2 M_RC1(ref C1 a) => _f1;
                private ref C2 M_RetRef(C1 a) => ref _f1;
                private unsafe int M_Pointer(C1* a) => 1;
                private int M_RS1(ref S1 a) => a.V;
                private static int Static(C1 a) => 1;
            }

            public static unsafe partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_f1")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2")]
                private static extern ref object CallField1(TargetClass tgt);
                [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_f2")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2")]
                private static extern ref readonly object CallField2(TargetClass tgt);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RetRef")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2")]
                private static extern ref object ReturnRef(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.C2&")]
                private static extern object ByRefNameOnPlainReturn(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                private static extern object ByRefNameOnObject(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                private static extern object PlainNameOnByRef(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_Pointer")]
                private static extern int PointerNameOnObject(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1*")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_Pointer")]
                private static extern int PointerNameOnIntPointer(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1*")] int* a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern object PlainNameOnString(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] string a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                private static extern object ByRefNameOnByRefString(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] ref string a);
                [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "MethodName")]
                private static extern ref int CallStaticMethod2([UnsafeAccessorType("_DoesNotExist_")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "MethodName")]
                private static extern ref int CallStaticMethod3([UnsafeAccessorType("UnsafeAccessorByRef.S1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RetRef")]
                [return: UnsafeAccessorType("UnsafeAccessorByRef.Missing")]
                private static extern ref object MissingOnByRefReturn(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern object MismatchThenValueType(TargetClass tgt,
                    [UnsafeAccessorType("UnsafeAccessorByRef.C1&")] object a, [UnsafeAccessorType("UnsafeAccessorByRef.S1")] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern object ValueTypeThenMissing(TargetClass tgt,
                    [UnsafeAccessorType("UnsafeAccessorByRef.S1")] object a, [UnsafeAccessorType("UnsafeAccessorByRef.Missing")] object b);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                private static extern object ValueTypeByRefWithoutTarget(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RS1")]
                private static extern int ValueTypeByRef(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "Static")]
                private static extern int StaticWithPlainNameOnByRef(TargetClass owner, [UnsafeAccessorType("UnsafeAccessorByRef.C1")] ref object a);
                // A value type stored back fails the call, whatever the receiver.
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RS1")]
                private static extern int ByRefReceiverThenValueTypeByRef(
                    [UnsafeAccessorType("UnsafeAccessorByRef.TargetClass&")] ref object tgt,
                    [UnsafeAccessorType("UnsafeAccessorByRef.S1&")] ref object a);

                public static int Run(int input)
                {
                    var tgt = TargetClass.Create();
                    object arg = new C1(input);
                    string text = "x";
                    object boxed = new S1();
                    object receiver = tgt;
                    return input switch
                    {
                        0 => Throws<NotSupportedException>(() => CallField1(tgt)),
                        1 => Throws<NotSupportedException>(() => CallField2(tgt)),
                        2 => Throws<NotSupportedException>(() => ReturnRef(tgt, arg)),
                        3 => Throws<BadImageFormatException>(() => ByRefNameOnPlainReturn(tgt, ref arg)),
                        4 => Throws<BadImageFormatException>(() => ByRefNameOnObject(tgt, arg)),
                        5 => Throws<BadImageFormatException>(() => PlainNameOnByRef(tgt, ref arg)),
                        6 => Throws<BadImageFormatException>(() => PointerNameOnObject(tgt, null!)),
                        7 => Throws<BadImageFormatException>(() => PointerNameOnIntPointer(tgt, null)),
                        8 => Throws<BadImageFormatException>(() => PlainNameOnString(tgt, text)),
                        9 => Throws<BadImageFormatException>(() => ByRefNameOnByRefString(tgt, ref text)),
                        10 => Throws<TypeLoadException>(() => CallStaticMethod2(null!)),
                        11 => Throws<NotSupportedException>(() => CallStaticMethod3(null!)),
                        12 => Throws<TypeLoadException>(() => MissingOnByRefReturn(tgt, arg)),
                        13 => Throws<NotSupportedException>(() => MismatchThenValueType(tgt, arg, null!)),
                        14 => Throws<NotSupportedException>(() => ValueTypeThenMissing(tgt, null!, null!)),
                        15 => Throws<MissingMethodException>(() => ValueTypeByRefWithoutTarget(tgt, ref boxed)),
                        16 => Throws<InvalidProgramException>(() => ValueTypeByRef(tgt, ref boxed)),
                        17 => Throws<BadImageFormatException>(() => StaticWithPlainNameOnByRef(tgt, ref arg)),
                        _ => Throws<InvalidProgramException>(() => ByRefReceiverThenValueTypeByRef(ref receiver, ref boxed)),
                    };
                }
            }
            """, 19),
        ["Names"] = ("""
            public sealed class TargetClass
            {
                public static TargetClass Create() => new();
                private int M_C1(C1 a) => a.Id;
                private int M_RC1(ref C1 a) => a.Id;
            }

            public static partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern int Empty(TargetClass tgt, [UnsafeAccessorType("")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern int Blank(TargetClass tgt, [UnsafeAccessorType(" ")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern int Unclosed(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                private static extern int ByRefOfByRef(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1&&")] ref object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern int TrailingSpace(TargetClass tgt, [UnsafeAccessorType(" UnsafeAccessorByRef.C1 ")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1")]
                private static extern int LeadingSpace(TargetClass tgt, [UnsafeAccessorType(" UnsafeAccessorByRef.C1")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_RC1")]
                private static extern int LeadingSpaceByRef(TargetClass tgt, [UnsafeAccessorType("  UnsafeAccessorByRef.C1&")] ref object a);

                public static int Run(int input)
                {
                    var tgt = TargetClass.Create();
                    object arg = new C1(input);
                    return input switch
                    {
                        0 => Throws<TypeLoadException>(() => Empty(tgt, arg)),
                        1 => Throws<ArgumentException>(() => Blank(tgt, arg)),
                        2 => Throws<ArgumentException>(() => Unclosed(tgt, arg)),
                        3 => Throws<TypeLoadException>(() => ByRefOfByRef(tgt, ref arg)),
                        4 => Throws<TypeLoadException>(() => TrailingSpace(tgt, arg)),
                        5 => LeadingSpace(tgt, arg) == 5 ? 1 : 2,
                        _ => LeadingSpaceByRef(tgt, ref arg) == 6 ? 1 : 2,
                    };
                }
            }
            """, 7),
        ["ValueTypesPointersArrays"] = ("""
            public sealed class TargetClass
            {
                public static TargetClass Create() => new();
                private int M_InS1(in S1 a) => a.V;
                private unsafe int M_S1Pointer(S1* a) => a == null ? 1 : 2;
                private unsafe int M_C1Pointer(C1* c) => c == null ? 1 : 2;
                private int M_C1Array(C1[] c) => 1;
                private int M_C1Array(C1[,] c) => 2;
                private int M_C1Array(C1[,,] c) => 3;
                private int M_C1Array(C1[][] c) => 4;
                private int M_C1Array(C1[][][] c) => 5;
                private int M_C1Array(C1[][,] c) => 6;
                private int M_S1Array(S1[] c) => 7;
                private int M_S1Array(S1[,] c) => 8;
                private int M_S1Array(S1[,,] c) => 9;
                private int M_S1Array(S1[][] c) => 10;
                private int M_S1Array(S1[][][] c) => 11;
                private int M_S1Array(S1[][,] c) => 12;
            }

            public static unsafe partial class EntryPoint
            {
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_InS1")]
                private static extern int InValueType(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1&")] in object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Pointer")]
                private static extern int S1Pointer(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1*")] void* a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Pointer")]
                private static extern int CallM_C1Pointer(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1*")] void* a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Array")]
                private static extern int CallM_C1Array(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Array")]
                private static extern int CallM_C1MDArray2(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[,]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Array")]
                private static extern int CallM_C1MDArray3(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[,,]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Array")]
                private static extern int CallM_C1JaggedArray2(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Array")]
                private static extern int CallM_C1JaggedArray3(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[][][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_C1Array")]
                private static extern int CallM_C1MixedArrays(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.C1[,][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Array")]
                private static extern int CallM_S1Array(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1[]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Array")]
                private static extern int CallM_S1MDArray2(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1[,]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Array")]
                private static extern int CallM_S1MDArray3(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1[,,]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Array")]
                private static extern int CallM_S1JaggedArray2(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1[][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Array")]
                private static extern int CallM_S1JaggedArray3(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1[][][]")] object a);
                [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "M_S1Array")]
                private static extern int CallM_S1MixedArrays(TargetClass tgt, [UnsafeAccessorType("UnsafeAccessorByRef.S1[,][]")] object a);

                public static int Run(int input)
                {
                    var tgt = TargetClass.Create();
                    switch (input)
                    {
                        case 0:
                        {
                            object boxed = new S1 { V = input + 5 };
                            return All(InValueType(tgt, in boxed) == 5, boxed is S1 { V: 5 });
                        }
                        case 1:
                        {
                            object nothing = null!;
                            return Throws<NullReferenceException>(() => InValueType(tgt, in nothing));
                        }
                        case 2:
                            return All(S1Pointer(tgt, null) == 1, CallM_C1Pointer(tgt, null) == 1);
                        case 3:
                            return All(
                                CallM_C1Array(tgt, Array.Empty<C1>()) == 1,
                                CallM_C1MDArray2(tgt, new C1[1, 1]) == 2,
                                CallM_C1MDArray3(tgt, new C1[1, 1, 1]) == 3,
                                CallM_C1JaggedArray2(tgt, new C1[0][]) == 4,
                                CallM_C1JaggedArray3(tgt, new C1[0][][]) == 5,
                                CallM_C1MixedArrays(tgt, new C1[0][,]) == 6);
                        case 4:
                            return All(
                                CallM_S1Array(tgt, Array.Empty<S1>()) == 7,
                                CallM_S1MDArray2(tgt, new S1[1, 1]) == 8,
                                CallM_S1MDArray3(tgt, new S1[1, 1, 1]) == 9,
                                CallM_S1JaggedArray2(tgt, new S1[0][]) == 10,
                                CallM_S1JaggedArray3(tgt, new S1[0][][]) == 11,
                                CallM_S1MixedArrays(tgt, new S1[0][,]) == 12);
                        default:
                            return Throws<InvalidCastException>(() => CallM_C1MDArray2(tgt, new C1[1]));
                    }
                }
            }
            """, 6),
    };
}
