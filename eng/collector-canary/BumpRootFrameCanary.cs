// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

internal static class Program
{
    public static int Main()
    {
        var caught = false;
        try
        {
            _ = LargeThrow();
        }
        catch (InvalidOperationException)
        {
            caught = true;
        }

        if (!caught || SmallOuterLarge() != 111 || LargeOuterSmall() != 104 ||
            !RuntimeTypeCacheWorks<string>(typeof(string)) ||
            !RuntimeTypeCacheWorks<int>(typeof(int)) ||
            IsString<int>() || !DictionaryComparersWork())
        {
            return 1;
        }

        Console.WriteLine(42);
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int SmallOuterLarge()
    {
        var root = new Box(7);
        var result = LargeOuterSmall();
        return root.Value + result;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int LargeOuterSmall()
    {
        var roots = new RootSet();
        var marker = Small(roots.R35);
        return roots.R00.Value + roots.R69.Value + marker;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int LargeThrow()
    {
        var roots = new RootSet();
        try
        {
            var marker = Small(roots.R00);
            if (marker == 0)
            {
                throw new InvalidOperationException();
            }
            return roots.R69.Value;
        }
        finally
        {
            GC.KeepAlive(roots.R69);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Small(Box value)
    {
        var allocation = new byte[16];
        allocation[0] = (byte)value.Value;
        GC.KeepAlive(allocation);
        return value.Value;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsString<T>() => typeof(T) == typeof(string);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool RuntimeTypeCacheWorks<T>(Type expected)
    {
        var first = typeof(T);
        GC.Collect();
        var second = typeof(T);
        return first == expected && ReferenceEquals(first, second) &&
            IsString<T>() == (expected == typeof(string));
    }

    private static bool DictionaryComparersWork()
    {
        var strings = new Dictionary<string, int>();
        var integers = new Dictionary<int, int>();
        return ReferenceEquals(strings.Comparer, EqualityComparer<string>.Default) &&
            ReferenceEquals(integers.Comparer, EqualityComparer<int>.Default);
    }

    private sealed class Box(int value)
    {
        public int Value { get; } = value;
    }

    private readonly struct RootSet
    {
        public RootSet()
        {
            R00 = new(0);
            R01 = new(1);
            R02 = new(2);
            R03 = new(3);
            R04 = new(4);
            R05 = new(5);
            R06 = new(6);
            R07 = new(7);
            R08 = new(8);
            R09 = new(9);
            R10 = new(10);
            R11 = new(11);
            R12 = new(12);
            R13 = new(13);
            R14 = new(14);
            R15 = new(15);
            R16 = new(16);
            R17 = new(17);
            R18 = new(18);
            R19 = new(19);
            R20 = new(20);
            R21 = new(21);
            R22 = new(22);
            R23 = new(23);
            R24 = new(24);
            R25 = new(25);
            R26 = new(26);
            R27 = new(27);
            R28 = new(28);
            R29 = new(29);
            R30 = new(30);
            R31 = new(31);
            R32 = new(32);
            R33 = new(33);
            R34 = new(34);
            R35 = new(35);
            R36 = new(36);
            R37 = new(37);
            R38 = new(38);
            R39 = new(39);
            R40 = new(40);
            R41 = new(41);
            R42 = new(42);
            R43 = new(43);
            R44 = new(44);
            R45 = new(45);
            R46 = new(46);
            R47 = new(47);
            R48 = new(48);
            R49 = new(49);
            R50 = new(50);
            R51 = new(51);
            R52 = new(52);
            R53 = new(53);
            R54 = new(54);
            R55 = new(55);
            R56 = new(56);
            R57 = new(57);
            R58 = new(58);
            R59 = new(59);
            R60 = new(60);
            R61 = new(61);
            R62 = new(62);
            R63 = new(63);
            R64 = new(64);
            R65 = new(65);
            R66 = new(66);
            R67 = new(67);
            R68 = new(68);
            R69 = new(69);
        }

        public readonly Box R00;
        public readonly Box R01;
        public readonly Box R02;
        public readonly Box R03;
        public readonly Box R04;
        public readonly Box R05;
        public readonly Box R06;
        public readonly Box R07;
        public readonly Box R08;
        public readonly Box R09;
        public readonly Box R10;
        public readonly Box R11;
        public readonly Box R12;
        public readonly Box R13;
        public readonly Box R14;
        public readonly Box R15;
        public readonly Box R16;
        public readonly Box R17;
        public readonly Box R18;
        public readonly Box R19;
        public readonly Box R20;
        public readonly Box R21;
        public readonly Box R22;
        public readonly Box R23;
        public readonly Box R24;
        public readonly Box R25;
        public readonly Box R26;
        public readonly Box R27;
        public readonly Box R28;
        public readonly Box R29;
        public readonly Box R30;
        public readonly Box R31;
        public readonly Box R32;
        public readonly Box R33;
        public readonly Box R34;
        public readonly Box R35;
        public readonly Box R36;
        public readonly Box R37;
        public readonly Box R38;
        public readonly Box R39;
        public readonly Box R40;
        public readonly Box R41;
        public readonly Box R42;
        public readonly Box R43;
        public readonly Box R44;
        public readonly Box R45;
        public readonly Box R46;
        public readonly Box R47;
        public readonly Box R48;
        public readonly Box R49;
        public readonly Box R50;
        public readonly Box R51;
        public readonly Box R52;
        public readonly Box R53;
        public readonly Box R54;
        public readonly Box R55;
        public readonly Box R56;
        public readonly Box R57;
        public readonly Box R58;
        public readonly Box R59;
        public readonly Box R60;
        public readonly Box R61;
        public readonly Box R62;
        public readonly Box R63;
        public readonly Box R64;
        public readonly Box R65;
        public readonly Box R66;
        public readonly Box R67;
        public readonly Box R68;
        public readonly Box R69;
    }
}
