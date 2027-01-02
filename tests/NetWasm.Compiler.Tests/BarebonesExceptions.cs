// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;

// What these advise against is what is tested.
#pragma warning disable CA1852, CA2200, CA2201, CS0649

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that throw, whose result and order of steps are the same in C# on .NET and in barebones C#. Desktop .NET runs this
// file as part of the tests, and BarebonesExceptionCompilationTests compiles it as a barebones program.
internal static unsafe class BarebonesExceptions
{
    public const int Count = 26;

    // Exceptions that were made and not deleted. Only a barebones program deletes at a known moment.
    public static int Live;

    private static int s_steps;
    private static int s_state;

    private class Error : Exception
    {
        public readonly int Code;

        public Error(int code)
        {
            Code = code;
            Live++;
        }

        ~Error() => Live--;
    }

    private class Small : Error
    {
        public Small(int code) : base(code) { }
    }

    private class Large<T> : Error
    {
        public readonly T Value;

        public Large(T value, int code) : base(code) => Value = value;
    }

    private class Other : Exception
    {
        public Other() => Live++;

        public Other(string text) : base(text) => Live++;

        ~Other() => Live--;
    }

    private interface IWorker { int Work(int value); }

    private struct Failing : IWorker
    {
        public int Work(int value) => value > 2 ? throw new Small(value) : value;
    }

    private struct Resource : IDisposable
    {
        public int Id;

        public void Dispose() => Step(50 + Id);
    }

    private struct Big { public long A, B, C, D; }

    // The low 5 bits choose the program and the rest is what it is given.
    public static int Run(int input)
    {
        s_steps = 17;
        int code = input >> 5;
        int result;
        try { result = Choose(input & 31, code); }
        catch (Error error) { result = 1000 + error.Code; }
        catch (Exception error) { result = 2000 + error.Message.Length; }
        return s_steps * 31 + result;
    }

    private static int Choose(int program, int code) => program switch
    {
        0 => Caught(code),
        1 => Returned(code),
        2 => Ordered(code),
        3 => Rethrown(code),
        4 => Replaced(code),
        5 => Wrapped(code),
        6 => Looped(code),
        7 => BlockInLoop(code),
        8 => ThrownAgain(code),
        9 => Nested(code),
        10 => Used(code),
        11 => CaughtInFinally(code),
        12 => FailedCondition(code),
        13 => State(code),
        14 => Worked(default(Failing), code),
        15 => Generic(code),
        16 => Deep(code, 40) + Deep(code + 1, 40),
        17 => InHandler(code),
        18 => ReplacedTwice(code),
        19 => Text(code),
        20 => LeftFromInside(code),
        21 => Expression(code),
        22 => TwoWays(code),
        23 => ThroughFrames(code),
        24 => ConditionInside(code),
        25 => LoopInHandler(code),
        _ => -1,
    };

    private static void Step(int value) => s_steps = s_steps * 31 + value;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Throw(int code)
    {
        if (code != 0) throw new Error(code);
    }

    private static int Caught(int code)
    {
        try { Throw(code); Step(1); }
        catch (Error error) { Step(2); return error.Code; }
        return 3;
    }

    private static int Returned(int code)
    {
        try
        {
            if (code == 2) return 5;
            Throw(code);
        }
        catch (Error error) { return -error.Code; }
        finally { Step(1); }
        return 7;
    }

    private static bool Is(Error error, int code)
    {
        Step(error.Code);
        return error.Code == code;
    }

    private static int Ordered(int code)
    {
        try { Throw(code); return 0; }
        catch (Small) { return 1; }
        catch (Error error) when (Is(error, 1)) { return 2; }
        catch (Error error) when (Is(error, 2)) { return 3; }
        catch (Exception) { return 4; }
    }

    private static int Rethrown(int code)
    {
        try { Throw(code); }
        catch (Error) { Step(1); throw; }
        finally { Step(2); }
        return 0;
    }

    private static int Replaced(int code)
    {
        try { Throw(code); }
        finally { if (code != 1) Throw(code + 1); }
        return 0;
    }

    private static int Wrapped(int code)
    {
        try { Throw(code); }
        catch (Error) { throw new Other("a text"); }
        return 0;
    }

    private static int Looped(int count)
    {
        int sum = 0;
        for (int index = 0; index < count * 9; index++)
        {
            try
            {
                if (index % 7 == 3) continue;
                if (index % 23 == 22) break;
                sum += index;
                if (index % 3 == 0) Throw(index);
                sum += 1000;
            }
            catch (Error error)
            {
                sum += error.Code * 2;
                if (error.Code == 6) continue;
                sum++;
            }
            finally { sum += 3; }
            sum += 10000;
        }
        return sum;
    }

    // The frames that an exception left are given back at each catch.
    private static int BlockInLoop(int code)
    {
        int sum = 0;
        for (int index = 0; index < 3000; index++)
        {
            try { sum += Deep(code + index % 5, 9); }
            catch (Error error) { sum += error.Code; }
        }
        return sum;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Deep(int code, int depth)
    {
        Big big = new Big { A = depth, B = code };
        Touch(ref big);
        if (depth == 0)
        {
            Throw(code);
            return 1;
        }
        return Deep(code, depth - 1) + (int)big.C;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Touch(ref Big big) => big.C = big.A + big.B;

    private static int ThrownAgain(int code)
    {
        try { Throw(code); }
        catch (Error error)
        {
            try { throw error; }
            catch (Error again) { Step(again == error ? 1 : 2); }
            // The outer catch still holds the object.
            return error.Code;
        }
        return 0;
    }

    private static int Nested(int code)
    {
        int state = 0;
        try
        {
            try
            {
                try { Throw(code); }
                finally { state |= 1; }
                state |= 32;
            }
            catch (Small) { state |= 2; }
            finally { state |= 4; }
            state |= 64;
        }
        catch (Error error) when (error.Code == code) { state |= 8; }
        return state;
    }

    private static int Used(int code)
    {
        try
        {
            using Resource first = new Resource { Id = 1 };
            using Resource second = new Resource { Id = 2 };
            Throw(code);
            Step(9);
        }
        catch (Error error) { return error.Code; }
        return 0;
    }

    private static int CaughtInFinally(int code)
    {
        try { Throw(code); }
        finally
        {
            try { Throw(code + 1); }
            catch (Error error) { Step(error.Code); }
        }
        return 0;
    }

    private static bool Fails(Error error) => throw new Small(error.Code + 1);

    // A condition that throws is false.
    private static int FailedCondition(int code)
    {
        try { Throw(code); }
        catch (Error error) when (Fails(error)) { return 1; }
        catch (Error error) { return error.Code; }
        return 0;
    }

    private static int State(int code)
    {
        s_state = 1;
        try { s_state = 2; Throw(code); s_state = 3; }
        catch (Error) { return s_state; }
        return s_state * 10;
    }

    private static int Worked<T>(T worker, int code) where T : IWorker
    {
        try { return worker.Work(code) + worker.Work(code + 1); }
        catch (Small small) { return -small.Code; }
    }

    private static int Generic(int code)
    {
        try
        {
            if (code == 1) throw new Large<int>(5, code);
            if (code == 2) throw new Large<long>(6, code);
            Throw(code);
        }
        catch (Large<int> error) { return error.Value; }
        catch (Large<long> error) { return (int)error.Value; }
        return 0;
    }

    private static int InHandler(int code)
    {
        try { Throw(code); }
        catch (Error first)
        {
            try { Throw(first.Code + 1); }
            catch (Error second) { return first.Code * 10 + second.Code; }
            finally { Step(first.Code); }
        }
        return 0;
    }

    private static int ReplacedTwice(int code)
    {
        try
        {
            try
            {
                try { Throw(code); }
                finally { Step(1); Throw(code + 1); }
            }
            finally { Step(2); Throw(code + 2); }
        }
        catch (Error error) when (error.Code == code + 2) { return error.Code; }
        return 0;
    }

    private static int Text(int code)
    {
        try
        {
            if (code == 1) throw new Other("four");
            throw new Exception("seven c", null);
        }
        catch (Other error) { return error.Message.Length; }
        catch (Exception error) { return error.Message.Length + (error.InnerException == null ? 10 : 0); }
    }

    private static int LeftFromInside(int code)
    {
        for (int index = 0; ; index++)
        {
            try
            {
                try { Throw(code); return index; }
                catch (Error error) when (error.Code > 2)
                {
                    try { if (index == 3) return 100 + error.Code; }
                    finally { Step(index); }
                    continue;
                }
                finally { Step(7); }
            }
            catch (Error error) { Step(error.Code); break; }
        }
        return 200;
    }

    private static int Expression(int code)
    {
        try { return 10 + (code < 2 ? code : throw new Small(code)); }
        catch (Small) { return 11; }
    }

    private static int TwoWays(int code)
    {
        int sum = 0;
        try
        {
            try { sum = 1; Throw(code); sum = 2; }
            catch (Error error) when (error.Code == 1) { sum += 10; Throw(code + 4); }
            sum += 100;
        }
        catch (Error error) { sum += error.Code * 1000; }
        return sum;
    }

    private static int ThroughFrames(int code)
    {
        try { return First(code); }
        catch (Error error) { return error.Code + s_steps % 7; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int First(int code)
    {
        try { return Second(code) + 1; }
        finally { Step(1); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Second(int code)
    {
        try { Throw(code); return 5; }
        catch (Small) { return 6; }
        finally { Step(2); }
    }

    private static int ConditionInside(int code)
    {
        int seen = 0;
        try
        {
            try { Throw(code); }
            catch (Error error) when (Add(ref seen, error.Code) > 100) { return 1; }
        }
        catch (Error error) when (Add(ref seen, 2) > 0 && error.Code != 3) { return seen; }
        catch (Error) { return -seen; }
        return 0;
    }

    private static int Add(ref int seen, int value) => seen = seen * 10 + value;

    private static int LoopInHandler(int code)
    {
        try { Throw(code); }
        catch (Error error)
        {
            int sum = 0;
            for (int index = 0; index < error.Code * 3; index++)
            {
                if (index == 7) break;
                sum += index * error.Code;
            }
            return sum;
        }
        return -1;
    }
}
