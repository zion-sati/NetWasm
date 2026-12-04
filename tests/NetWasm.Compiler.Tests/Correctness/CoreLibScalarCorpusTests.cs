// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class CoreLibScalarCorpusTests(CorrectnessTestRunner runner)
{
    // A Clamp whose minimum is above its maximum throws ArgumentException with desktop's message, which names
    // both bounds as they format: a negative bound keeps its sign, a decimal its scale. Each type's own Clamp,
    // Sign and Abs, called directly or through generic math, throws as Math's does, and a type with no Clamp of
    // its own (char) throws through INumber's, which formats its bounds as that type.
    [Fact]
    public void ClampSignAndAbsThrowWithDesktopsMessages() => runner.Run(new(
            "ClampSignAbsMessages",
            "NetWasm.Correctness.ClampSignAbsMessages",
            """
            using System;
            using System.Numerics;

            namespace NetWasm.Correctness.ClampSignAbsMessages;

            public static class EntryPoint
            {
                private const string NaN = "Function does not accept floating point Not-a-Number values.";
                private const string Negate = "Negating the minimum value of a twos complement number is invalid.";

                public static int Trace() => 0;

                public static int Run(int input)
                {
                    var result = 0;
                    result |= Check<ArgumentException>(() => Math.Clamp(input, input + 5, input + 3), "'5' cannot be greater than 3.", 1 << 0);
                    result |= Check<ArgumentException>(() => Math.Clamp((long)input, input - 1L, input - 5L), "'-1' cannot be greater than -5.", 1 << 1);
                    result |= Check<ArgumentException>(() => Math.Clamp((double)input, input + 3.5, input + 1.5), "'3.5' cannot be greater than 1.5.", 1 << 2);
                    result |= Check<ArgumentException>(() => Math.Clamp((decimal)input, input + 2.50m, input + 1.25m), "'2.50' cannot be greater than 1.25.", 1 << 3);
                    result |= Check<ArgumentException>(() => Half.Clamp((Half)input, (Half)(input + 2.5f), (Half)(input + 0.5f)), "'2.5' cannot be greater than 0.5.", 1 << 4);
                    result |= Check<ArgumentException>(() => Int128.Clamp(input, (Int128)input + 7, (Int128)input + 2), "'7' cannot be greater than 2.", 1 << 5);
                    result |= Check<ArgumentException>(() => UInt128.Clamp((UInt128)input, (UInt128)(input + 9), (UInt128)(input + 4)), "'9' cannot be greater than 4.", 1 << 6);
                    result |= Check<ArgumentException>(() => Math.Clamp((nint)input, (nint)(input + 6), (nint)(input + 1)), "'6' cannot be greater than 1.", 1 << 7);
                    result |= Check<ArgumentException>(() => Math.Clamp((float)input, input + 0.25f, input - 0.75f), "'0.25' cannot be greater than -0.75.", 1 << 8);
                    result |= Check<ArgumentException>(() => int.Clamp(input, input + 5, input + 3), "'5' cannot be greater than 3.", 1 << 9);
                    result |= Check<ArgumentException>(() => ClampOf((char)(input + 'b'), (char)(input + 'b'), (char)(input + 'a')), "'b' cannot be greater than a.", 1 << 10);
                    result |= Check<ArgumentException>(() => ClampOf((float)input, input + 0.25f, input - 0.75f), "'0.25' cannot be greater than -0.75.", 1 << 11);
                    result |= Check<ArgumentException>(() => ClampOf((nuint)input, (nuint)(input + 9), (nuint)(input + 4)), "'9' cannot be greater than 4.", 1 << 12);
                    result |= Check<ArgumentException>(() => ClampOf((sbyte)input, (sbyte)(input - 2), (sbyte)(input - 6)), "'-2' cannot be greater than -6.", 1 << 13);
                    result |= Check<ArgumentException>(() => float.ClampNative(input, input + 2.5f, input + 0.5f), "'2.5' cannot be greater than 0.5.", 1 << 14);
                    result |= Check<ArgumentException>(() => double.ClampNative(input, input + 2.5, input + 0.5), "'2.5' cannot be greater than 0.5.", 1 << 15);
                    result |= Check<ArithmeticException>(() => double.Sign(input / (double)input), NaN, 1 << 16);
                    result |= Check<ArithmeticException>(() => SignOf(input / (float)input), NaN, 1 << 17);
                    result |= Check<OverflowException>(() => AbsOf(int.MinValue + input), Negate, 1 << 18);
                    result |= Check<OverflowException>(() => AbsOf(nint.MinValue + input), Negate, 1 << 19);
                    result |= Check<OverflowException>(() => sbyte.Abs((sbyte)(sbyte.MinValue + input)), Negate, 1 << 20);
                    return result;
                }

                private static T ClampOf<T>(T value, T min, T max) where T : INumber<T> => T.Clamp(value, min, max);

                private static int SignOf<T>(T value) where T : INumber<T> => T.Sign(value);

                private static T AbsOf<T>(T value) where T : INumber<T> => T.Abs(value);

                private static int Check<TException>(Action action, string expected, int bit) where TException : Exception
                {
                    try
                    {
                        action();
                    }
                    catch (Exception exception) when (exception.GetType() == typeof(TException))
                    {
                        return exception.Message == expected ? bit : 0;
                    }

                    return 0;
                }
            }
            """,
            [0])
    {
        ExpectedReturnValue = (1 << 21) - 1,
    });

    // The number types ported from upstream in place of their stand-ins throw as desktop does, with its messages where
    // the type's own code supplies them (the stand-ins threw several without one), and parse and format as desktop
    // does. A throw that goes through a shared helper (a parameterless exception's default message, the integer
    // parser's FormatException, NumberFormatInfo's style check, Convert's narrowing overflow) checks the exception's type
    // only: those messages are not upstream's yet, for every integer type alike.
    [Fact]
    public void PortedNumberTypesThrowParseAndFormatAsDesktop() => runner.Run(new(
            "PortedNumberTypes",
            "NetWasm.Correctness.PortedNumberTypes",
            """
            using System;
            using System.Globalization;
            using System.Numerics;

            namespace NetWasm.Correctness.PortedNumberTypes;

            public static class EntryPoint
            {
                private const string ByteRange = "Value was either too large or too small for an unsigned byte.";

                public static int Trace() => 0;

                public static int Run(int input)
                {
                    var result = 0;
                    var one = (byte)(input + 1);
                    result |= Check<ArgumentException>(() => ((IComparable)one).CompareTo("x"), "Object must be of type Byte.", 1 << 0);
                    result |= Check<FormatException>(() => byte.Parse("abc"), null, 1 << 1);
                    result |= Check<OverflowException>(() => byte.Parse("300"), ByteRange, 1 << 2);
                    result |= Check<ArgumentNullException>(() => byte.Parse((string)null!), null, 1 << 3);
                    result |= Check<ArgumentException>(() => byte.Parse("1", NumberStyles.HexNumber | NumberStyles.AllowExponent), null, 1 << 4);
                    result |= Check<InvalidCastException>(() => ((IConvertible)one).ToDateTime(null), "Invalid cast from 'Byte' to 'DateTime'.", 1 << 5);
                    result |= Check<OverflowException>(() => CreateChecked<byte, int>(input + 300), null, 1 << 6);
                    result |= Check<FormatException>(() => byte.Parse("12a"u8), null, 1 << 7);
                    result |= Check<OverflowException>(() => byte.Parse("256".AsSpan()), ByteRange, 1 << 8);
                    result |= Check<OverflowException>(() => byte.Parse("-1"), ByteRange, 1 << 9);
                    var formats = $"{((byte)(input + 255)).ToString("X4")} {((byte)(input + 200)).ToString("N0", CultureInfo.InvariantCulture)} " +
                        $"{((byte)(input + 7)).ToString("D3")} {((byte)(input + 12)).ToString("C0", CultureInfo.InvariantCulture)} {byte.Parse("  42  ")} " +
                        $"{byte.Parse("ff", NumberStyles.HexNumber)} {byte.TryParse("", out _)} {byte.Parse("+7")}";
                    result |= formats == "00FF 200 007 \u00a412 42 255 False 7" ? 1 << 10 : 0;
                    result |= Check<ArgumentException>(() => ((IComparable)(sbyte)input).CompareTo("x"), "Object must be of type SByte.", 1 << 11);
                    result |= Check<ArgumentException>(() => ((IComparable)(short)input).CompareTo("x"), "Object must be of type Int16.", 1 << 12);
                    result |= Check<ArgumentException>(() => ((IComparable)(ushort)input).CompareTo("x"), "Object must be of type UInt16.", 1 << 13);
                    result |= Check<ArgumentException>(() => ((IComparable)input).CompareTo("x"), "Object must be of type Int32.", 1 << 14);
                    result |= Check<ArgumentException>(() => ((IComparable)(uint)input).CompareTo("x"), "Object must be of type UInt32.", 1 << 15);
                    result |= Check<ArgumentException>(() => ((IComparable)(long)input).CompareTo("x"), "Object must be of type Int64.", 1 << 16);
                    result |= Check<ArgumentException>(() => ((IComparable)(ulong)input).CompareTo("x"), "Object must be of type UInt64.", 1 << 17);
                    result |= Check<OverflowException>(() => sbyte.Parse("200"), "Value was either too large or too small for a signed byte.", 1 << 18);
                    result |= Check<OverflowException>(() => short.Parse("40000"), "Value was either too large or too small for an Int16.", 1 << 19);
                    result |= Check<OverflowException>(() => ushort.Parse("-1"), "Value was either too large or too small for a UInt16.", 1 << 20);
                    result |= Check<OverflowException>(() => int.Parse("3000000000"), "Value was either too large or too small for an Int32.", 1 << 21);
                    result |= Check<OverflowException>(() => uint.Parse("-1"), "Value was either too large or too small for a UInt32.", 1 << 22);
                    result |= Check<OverflowException>(() => long.Parse("9999999999999999999"), "Value was either too large or too small for an Int64.", 1 << 23);
                    result |= Check<OverflowException>(() => ulong.Parse("-1"), "Value was either too large or too small for a UInt64.", 1 << 24);
                    result |= Check<InvalidCastException>(() => ((IConvertible)input).ToDateTime(null), "Invalid cast from 'Int32' to 'DateTime'.", 1 << 25);
                    result |= Check<OverflowException>(() => ((IConvertible)(70000L + input)).ToChar(null), null, 1 << 26);
                    result |= Check<OverflowException>(() => ((IConvertible)(300u + (uint)input)).ToSByte(null), null, 1 << 27);
                    var integers = $"{(input - 42).ToString("X")} {(int.MinValue + input).ToString("N0", CultureInfo.InvariantCulture)} {ulong.MaxValue - (ulong)input} " +
                        $"{(input - 5L).ToString("D4")} {short.Parse("-7")} {uint.Parse("ff", NumberStyles.HexNumber)} {long.Parse("  -9  ")} {((sbyte)(input - 3)).ToString("x2")}";
                    result |= integers == "FFFFFFD6 -2,147,483,648 18446744073709551615 -0005 -7 255 -9 fd" ? 1 << 28 : 0;
                    return result;
                }

                private static TTo CreateChecked<TTo, TFrom>(TFrom value)
                    where TTo : INumberBase<TTo> where TFrom : INumberBase<TFrom> => TTo.CreateChecked(value);

                private static int Check<TException>(Action action, string? expected, int bit) where TException : Exception
                {
                    try
                    {
                        action();
                    }
                    catch (Exception exception) when (exception.GetType() == typeof(TException))
                    {
                        return expected is null || exception.Message == expected ? bit : 0;
                    }

                    return 0;
                }
            }
            """,
            [0])
    {
        ExpectedReturnValue = (1 << 29) - 1,
    });

    // Boolean, Char, Single, Double, IntPtr and UIntPtr from upstream: their throws, parsing and formatting as desktop's
    // (values chosen to print the same on wasm32 and wasm64).
    [Fact]
    public void PortedBooleanCharFloatingAndNativeTypesThrowParseAndFormatAsDesktop() => runner.Run(new(
            "PortedNumberTypesRest",
            "NetWasm.Correctness.PortedNumberTypesRest",
            """
            using System;
            using System.Globalization;

            namespace NetWasm.Correctness.PortedNumberTypesRest;

            public static class EntryPoint
            {
                public static int Trace() => 0;

                public static int Run(int input)
                {
                    var result = 0;
                    result |= Check<ArgumentException>(() => ((IComparable)(input == 0)).CompareTo("x"), "Object must be of type Boolean.", 1 << 0);
                    result |= Check<FormatException>(() => bool.Parse("maybe"), null, 1 << 1);
                    result |= Check<ArgumentException>(() => ((IComparable)(char)('a' + input)).CompareTo("x"), "Object must be of type Char.", 1 << 2);
                    result |= Check<ArgumentOutOfRangeException>(() => char.ConvertFromUtf32(0x110000 + input), null, 1 << 3);
                    result |= Check<ArgumentOutOfRangeException>(() => char.ConvertToUtf32((char)(0xDC00 + input), 'a'), null, 1 << 4);
                    result |= Check<ArgumentException>(() => ((IComparable)(1.5f + input)).CompareTo("x"), "Object must be of type Single.", 1 << 5);
                    result |= Check<ArgumentException>(() => ((IComparable)(2.5 + input)).CompareTo("x"), "Object must be of type Double.", 1 << 6);
                    result |= Check<FormatException>(() => float.Parse("abc", CultureInfo.InvariantCulture), null, 1 << 7);
                    result |= Check<ArgumentNullException>(() => double.Parse((string)null!), null, 1 << 8);
                    result |= Check<ArgumentException>(() => ((IComparable)(nint)input).CompareTo("x"), "Object must be of type IntPtr.", 1 << 9);
                    result |= Check<ArgumentException>(() => ((IComparable)(nuint)(uint)input).CompareTo("x"), "Object must be of type UIntPtr.", 1 << 10);
                    result |= Check<FormatException>(() => nint.Parse("abc"), null, 1 << 11);
                    var invariant = CultureInfo.InvariantCulture;
                    var formats = $"{(1.5f + input).ToString(invariant)} {(-0.0 - input).ToString(invariant)} {double.Parse("1e3", invariant).ToString(invariant)} " +
                        $"{float.MaxValue.ToString(invariant)} {((nint)(input - 1)).ToString(invariant)} {((nuint)(uint)(input + 7)).ToString("X")} " +
                        $"{char.ToUpperInvariant((char)('q' + input))} {bool.Parse(" True ")} {char.IsLetter((char)(0xE9 + input))} " +
                        $"{char.GetNumericValue((char)('5' + input)).ToString(invariant)} {double.Parse("0x10".Length.ToString(invariant), invariant)}";
                    result |= formats == "1.5 -0 1000 3.4028235E+38 -1 7 Q True True 5 4" ? 1 << 12 : 0;
                    return result;
                }

                private static int Check<TException>(Action action, string? expected, int bit) where TException : Exception
                {
                    try
                    {
                        action();
                    }
                    catch (Exception exception) when (exception.GetType() == typeof(TException))
                    {
                        return expected is null || exception.Message == expected ? bit : 0;
                    }

                    return 0;
                }
            }
            """,
            [0])
    {
        ExpectedReturnValue = (1 << 13) - 1,
        ExecuteOptimizedWasm = true,
    });

    [Fact]
    public void ObjectDisposedExceptionThrowIfPreservesExceptionClassAndHResult() => runner.Run(new(
            "ObjectDisposedExceptionThrowIf",
            "NetWasm.Correctness.ObjectDisposedExceptionThrowIf",
            """
            using System;

            namespace NetWasm.Correctness.ObjectDisposedExceptionThrowIf;

            public static class EntryPoint
            {
                public static int Trace() => 0;

                public static int Run(int input)
                {
                    var result = 1;
                    ObjectDisposedException.ThrowIf(false, new object());

                    try
                    {
                        ObjectDisposedException.ThrowIf(true, new object());
                    }
                    catch (ObjectDisposedException exception)
                    {
                        if (exception.HResult == unchecked((int)0x80131622))
                        {
                            result |= 2;
                        }
                    }

                    try
                    {
                        ObjectDisposedException.ThrowIf(true, typeof(object));
                    }
                    catch (ObjectDisposedException exception)
                    {
                        if (exception.HResult == unchecked((int)0x80131622))
                        {
                            result |= 4;
                        }
                    }

                    return result;
                }
            }
            """,
            [0])
    {
        ExpectedReturnValue = 7,
    });

    [Fact]
    public void WideAndGenericScalarsMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new(
            "CoreLibScalarCorpus",
            "NetWasm.Correctness.CoreLibScalars",
            """
            namespace NetWasm.Correctness.CoreLibScalars;

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    return input switch
                    {
                        0 => System.Int128.Parse("170141183460469231731687303715884105").ToString().Length,
                        1 => System.UInt128.Parse("340282366920938463463374607431768210").ToString().Length,
                        2 => GenericAndHashContract(),
                        3 => ((System.Half)1.5f + (System.Half)2.25f).GetHashCode(),
                        4 => RandomChecksum(),
                        _ => System.Math.Clamp(input - 7, -4, 4),
                    };
                }

                private static T Add<T>(T left, T right)
                    where T : System.Numerics.IAdditionOperators<T, T, T> => left + right;

                private static int GenericAndHashContract()
                {
                    var value = Add(System.Int128.CreateChecked(13), (System.Int128)7);
                    var equal = System.Int128.Parse("20");
                    return value == equal && value.GetHashCode() == equal.GetHashCode() ? 1 : 0;
                }

                private static int RandomChecksum()
                {
                    var random = new System.Random(12345);
                    return unchecked((random.Next(1, 1000) * 31) + random.Next(1, 1000));
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4, 5])
        {
            // Only this input is a success predicate; the other scalar results
            // are observations compared with desktop, not pass/fail sentinels.
            ExpectedReturnValues = ImmutableDictionary<int, int>.Empty.Add(2, 1),
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
