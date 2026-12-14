// Copied from dotnet/performance src/benchmarks/micro/runtime/Benchstones/BenchF/NewtE.cs, Simpsn.cs and Trap.cs at
// ceb046992aa203f881d7c8a29d50a105805ecb42. Each returned a constant, so Mono AOT's LLVM deleted the work and timed an
// empty loop; here each folds every iteration's result into the value it returns, so every runtime does all of it.
// Each outer iteration repeats the same computation, so the last one's result alone would leave the others dead.
// exclusions.txt leaves the originals out; the cases keep their names.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using BenchmarkDotNet.Attributes;
using MicroBenchmarks;

namespace Benchstone.BenchF;

[BenchmarkCategory(Categories.Runtime, Categories.Benchstones, Categories.JIT, Categories.BenchF)]
public class NewtE
{
    public const int Iterations = 1000000;

    [Benchmark(Description = nameof(NewtE))]
    public double Test()
    {
        double result = 0;
        double idgb, a, b, x, y, deltaX, deltaY;
        a = 0;
        b = 0;
        x = 0;
        y = 0;
        idgb = 0;

        if (idgb != 0)
        {
            System.Console.WriteLine("{0}, {1}, F(x,y) , G(x,y) \n", x, y);
        }

        for (int j = 1; j <= Iterations; j++)
        {
            x = 1.0;
            y = (-2.0);
            a = F(x, y);
            b = G(x, y);
            if (idgb != 0)
            {
                System.Console.WriteLine(" {0}, {1}, {2}, {3}\n", x, y, a, b);
            }

            for (int i = 1; i <= 20; i++)
            {
                deltaX = (-F(x, y) * GY(x, y) + G(x, y) * FY(x, y)) / (FX(x, y) * GY(x, y) - FY(x, y) * GX(x, y));
                deltaY = (-G(x, y) * FX(x, y) + F(x, y) * GX(x, y)) / (FX(x, y) * GY(x, y) - FY(x, y) * GX(x, y));
                x = x + deltaX;
                y = y + deltaY;
                a = F(x, y);
                b = G(x, y);
                if (idgb != 0)
                {
                    System.Console.WriteLine("{0}, {1}, {2}, {3}, {4}\n", i, x, y, a, b);
                }

                if ((System.Math.Abs(deltaX) < 0.000001) && (System.Math.Abs(deltaY) < 0.000001) &&
                   (System.Math.Abs(a) < 0.000001) && (System.Math.Abs(b) < 0.000001))
                {
                    goto L11;
                }
            }
            if (idgb != 0)
            {
                System.Console.WriteLine("FAILED TO CONVERGE IN 20 ITERATIONS\n");
            }

        L11:
            {
                result += x + y;
            }
        }

        return result;
    }

    private static double F(double x, double y)
    {
        return ((x) + 3 * System.Math.Log(x) / System.Math.Log(10.0) - (y) * (y));
    }

    private static double G(double x, double y)
    {
        return (2 * (x) * (x) - (x) * (y) - 5 * (x) + 1);
    }

    private static double FX(double x, double y)
    {
        return (1 + 3 / (System.Math.Log(10.0) * (x)));
    }

    private static double FY(double x, double y)
    {
        return ((-2) * (y));
    }

    private static double GX(double x, double y)
    {
        return (4 * (x) - (y) - 5);
    }

    private static double GY(double x, double y)
    {
        return (-(x));
    }
}

[BenchmarkCategory(Categories.Runtime, Categories.Benchstones, Categories.JIT, Categories.BenchF)]
public class Simpsn
{
    public const int Iterations = 90000;

    [Benchmark(Description = nameof(Simpsn))]
    public double Test()
    {
        double result = 0;
        double a, b, x, s, c, h, hov2, half, t1;
        int idbg, n, nm1;

        s = 0;
        idbg = 0;
        if (idbg != 0)
        {
            System.Console.WriteLine("simpsons rule\n");
        }

        for (int j = 1; j <= Iterations; j++)
        {
            a = 0;
            b = 1;
            c = 4;
            n = 100;
            h = (b - a) / n;
            hov2 = h / System.Math.Sqrt(c);
            s = 0;
            t1 = a + hov2;
            half = F(t1);
            nm1 = n - 1;
            for (int i = 1; i <= nm1; i++)
            {
                x = a + i * h;
                s = s + F(x);
                t1 = x + hov2;
                half = half + F(t1);
                s = (h / 6) * (F(a) + 4 * half + 2 * s + F(b));
                if (idbg != 0)
                {
                    System.Console.WriteLine(" integral from a = {0} to b = {1} for n = {2} is {3}\n", a, b, n, s);
                }
            }
            result += s;
        }

        return result;
    }

    private static double F(double x)
    {
        return (System.Math.Exp((-(x)) * 2));
    }
}

[BenchmarkCategory(Categories.Runtime, Categories.Benchstones, Categories.JIT, Categories.BenchF)]
public class Trap
{
    public const int Iterations = 240000;

    [Benchmark(Description = nameof(Trap))]
    public double Test()
    {
        double result = 0;
        int nm1, idbg;
        double t2, cortrp, trap, a, b, h;
        trap = 0.0;
        cortrp = 0.0;

        idbg = 0;
        for (int j = 1; j <= Iterations; j++)
        {
            a = 0;
            b = 1;
            if (idbg != 0)
            {
                System.Console.WriteLine("trapazoid sum    corr.trap sum \n");
            }

            for (int n = 10; n <= 15; n++)
            {
                h = (b - a) / n;
                nm1 = n - 1;
                trap = (F(a) + F(b)) / 2;
                for (int i = 1; i <= nm1; i++)
                {
                    t2 = a + i * h;
                    trap = trap + F(t2);
                }
                trap = trap * h;
                cortrp = trap + h * h * (FPrime(a) - FPrime(b)) / 12;
                result += cortrp;
                if (idbg != 0)
                {
                    System.Console.WriteLine("{0}, {1}, {2}\n", n, trap, cortrp);
                }
            }
        }

        return result;
    }

    private static double F(double x)
    {
        return (System.Math.Exp(-(x) * (x)));
    }

    private static double FPrime(double x)
    {
        return ((-2) * (x) * (F(x)));
    }
}
