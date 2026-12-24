// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A callvirt checks its receiver for null after its arguments are evaluated
// and before the callee runs. A callee inlined because its first effect reads
// a property of the receiver, through the accessor or a callvirt, must throw
// NullReferenceException at the same point.
public sealed class InlinedReceiverCheckTests(CorrectnessTestRunner runner)
{
    // Oz inlines the calls inside the loop; O3 inlines the one after it too.
    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ACalleeReadingAReceiverPropertyFirstFaultsLikeTheCall(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "InlinedReceiverCheck" + optimization,
            "NetWasm.Correctness.InlinedReceiverCheck",
            Source,
            [0, 1, 4])
        {
            Optimization = optimization,
        });

    // The callee only passes its receiver on, and what it calls reads the receiver first inside a try, so what the try's
    // own handler does with a null receiver must not stand in for the fault at the call.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ACalleeWhoseReceiverIsReadInsideATryFaultsAtTheCall(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "GuardedReceiverRead" + optimization,
            "NetWasm.Correctness.GuardedReceiverRead",
            GuardedSource,
            [.. Enumerable.Range(0, 24)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
        });

    private const string GuardedSource =
            """
            using System;

            namespace NetWasm.Correctness.GuardedReceiverRead;

            public readonly struct Reader
            {
                private readonly Shape _shape;
                public readonly int Size;

                public Reader(Shape shape)
                {
                    _shape = shape;
                    try
                    {
                        Size = shape.Size;
                    }
                    catch (NullReferenceException)
                    {
                        Size = -3;
                    }
                }
            }

            public sealed class Shape
            {
                public int Size;

                public int Caught() => ReadCaught();
                public int CaughtDeeper() => Caught();
                public int Cleaned() => ReadCleaned();
                public int Filtered() => ReadFiltered();
                public Reader Read() => new(this);
                public int Plain() => ReadPlain();

                private int ReadCaught()
                {
                    try
                    {
                        return Size;
                    }
                    catch (NullReferenceException)
                    {
                        return -7;
                    }
                }

                private int ReadCleaned()
                {
                    try
                    {
                        return Size;
                    }
                    finally
                    {
                        EntryPoint.Cleanups++;
                    }
                }

                private int ReadFiltered()
                {
                    try
                    {
                        return Size;
                    }
                    catch (Exception) when (++EntryPoint.Cleanups > 0)
                    {
                        return -9;
                    }
                }

                // Only the read itself is outside the try, so the call may drop its own check.
                private int ReadPlain()
                {
                    var size = Size;
                    try
                    {
                        return 100 / size;
                    }
                    catch (DivideByZeroException)
                    {
                        return -11;
                    }
                }
            }

            public static class EntryPoint
            {
                public static int Cleanups;

                public static int Run(int input)
                {
                    Shape?[] shapes = [new Shape { Size = input }, null, new Shape(), null];
                    Cleanups = 0;
                    var sum = 0;
                    var faults = 0;
                    for (var index = 0; index < shapes.Length; index++)
                    {
                        var shape = shapes[index];
                        try
                        {
                            sum = sum * 31 + (input % 6) switch
                            {
                                0 => shape!.Caught(),
                                1 => shape!.CaughtDeeper(),
                                2 => shape!.Cleaned(),
                                3 => shape!.Filtered(),
                                4 => shape!.Read().Size,
                                _ => shape!.Plain(),
                            };
                        }
                        catch (NullReferenceException)
                        {
                            faults++;
                        }
                    }
                    return unchecked(sum * 1009 + faults * 101 + Cleanups);
                }

                public static int Trace() => 0;
            }
            """;

    private const string Source =
            """
            using System;

            namespace NetWasm.Correctness.InlinedReceiverCheck;

            public class Shape
            {
                public int Width { get; set; }
                public virtual int Depth => 3;

                public int Area(int scale) => Width * scale + 1;

                public int Volume(int scale) => Depth * scale + Width;

                // Its first effect is no receiver read, so a null receiver must
                // fault before the count changes.
                public int Counted(int scale)
                {
                    EntryPoint.Count++;
                    return Width * scale;
                }
            }

            public sealed class Box : Shape
            {
                public override int Depth => 5;
            }

            public static class EntryPoint
            {
                private static int s_arguments;

                public static int Count;

                public static int Run(int input)
                {
                    Shape?[] shapes = [new Shape { Width = input }, null, new Box { Width = input + 2 }, null];
                    var sum = 0;
                    var faults = 0;
                    for (var index = 0; index < shapes.Length * 3; index++)
                    {
                        var shape = shapes[index % shapes.Length];
                        try
                        {
                            sum += shape!.Area(Argument(index));
                        }
                        catch (NullReferenceException)
                        {
                            faults += 1;
                        }
                        try
                        {
                            sum += shape!.Volume(Argument(index));
                        }
                        catch (NullReferenceException)
                        {
                            faults += 100;
                        }
                        try
                        {
                            sum += shape!.Counted(Argument(index));
                        }
                        catch (NullReferenceException)
                        {
                            faults += 1000;
                        }
                    }
                    try
                    {
                        sum += shapes[input & 1]!.Area(Argument(input));
                    }
                    catch (NullReferenceException)
                    {
                        faults += 10000;
                    }
                    return unchecked(sum * 1000003 + faults * 31 + s_arguments * 7 + Count);
                }

                // Arguments are evaluated before the receiver check faults.
                private static int Argument(int value)
                {
                    s_arguments++;
                    return value + 1;
                }

                public static int Trace() => 0;
            }
            """;
}
