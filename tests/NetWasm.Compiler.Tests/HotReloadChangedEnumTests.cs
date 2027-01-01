// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An edit may give an enum a member or take one from it. Code that shows its names, or asks which it has, answers as a
// fresh build's does, without being edited itself.
public sealed class HotReloadChangedEnumTests(HotReloadProgramRunner programs)
{
    private const string Moods = "Good, Bad = 4";
    private const string Modes = "None, Read, Write";
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadChangedEnums");

    [Theory]
    [InlineData("Good, Bad = 4, Odd", "(int)Mood.Odd")]
    [InlineData("Good, Bad = 4, Odd = 7", "Told(Mood.Odd, Mood.Bad)")]
    [InlineData("Good, Odd = 2, Bad = 4", "Sum(Mood.Odd.ToString())")]
    [InlineData("Low = -1, Good, Bad = 4", "Boxed(Mood.Low)")]
    // A second name for a value that has one.
    [InlineData("Good, Fine = 0, Bad = 4", "Told(Mood.Fine, Mood.Bad)")]
    [InlineData("Good, Bad = 4, Odd = 7", "0")]
    public void AnAddedMemberIsServed(string members, string asked) =>
        Follow(members, "last, last", Source(Moods, "0"), Source(members, asked), Source(members, $"1000 + ({asked})"));

    // Two flags together have had a text of two names.
    [Theory]
    [InlineData("None, Read, Write, Both")]
    [InlineData("None, Read, Write, Hidden = 8, All = 11")]
    public void AnAddedFlagIsServed(string members) =>
        Follow(members, "last, last", Source(Moods, "0"), Source(Moods, "0", members), Source(Moods, "Written(Mode.Read | Mode.Write) + Boxed(Mode.Write)", members));

    [Fact]
    public void AMemberIsTakenBackAndAddedAgain() => Follow("again", "last, last, last, last", Source(Moods, "0"), Source(Moods + ", Odd", "Told(Mood.Odd, Mood.Bad)"), Source(Moods, "0"),
        Source(Moods + ", Odd", "Told(Mood.Odd, Mood.Bad)"), Source(Moods + ", Odd, Even", "Told(Mood.Even, Mood.Odd)"));

    // Nobody edited the code that puts the enum into text, so the build's warning of the query in it is the one it had (NW1019).
    [Fact]
    public void AMethodWithAWarningIsCompiledAgain()
    {
        const string Warned = """
            public sealed class MarkAttribute : Attribute;
            public static class Warned
            {
                public static int Ask(Mood mood, int value)
                {
                    try { return typeof(Warned).GetCustomAttributes(value > 100 ? typeof(MarkAttribute) : typeof(FlagsAttribute), false).Length; }
                    catch (PlatformNotSupportedException) { return mood.ToString().Length * 100 + mood.ToString()[0]; }
                }
            }
            """;
        Follow("warned", "last, last", Source(Moods, "Warned.Ask(Mood.Bad, value)", types: Warned), Source(Moods + ", Odd", "Warned.Ask(Mood.Odd, value)", types: Warned),
            Source(Moods + ", Odd, Uneven", "Warned.Ask(Mood.Uneven, value) + 1", types: Warned));
    }

    [Fact]
    public void ARenamedMemberIsServed() => Follow("renamed", "last, last", Source(Moods, "0"), Source("Good, Worse = 4", "0"), Source("Good, Worse = 4", "Told(Mood.Worse, Mood.Good)"));

    // The list has both, whichever came first.
    [Fact]
    public void AnAddedEnumAndAChangedOneAreServedTogether()
    {
        const string Later = "public enum Later : byte { One = 1, Two = 2 }", Longer = "public enum Later : byte { One = 1, Two = 2, Three = 3 }";
        Follow("together", "last, last, last", Source(Moods, "0"), Source(Moods + ", Odd", "Told(Later.One, Later.Two)", types: Later),
            Source(Moods + ", Odd", "Told(Later.One, Later.Two) + Told(Mood.Odd, Mood.Bad)", types: Longer), Source(Moods + ", Odd, Even", "Boxed(Later.Three)", types: Longer));
    }

    // The code's constants are of the values the enum had.
    [Fact]
    public void AnotherValueStartsTheAppAgain() => Follow("moved", "restart", Source(Moods, "0"), Source("Good, Odd, Bad = 5", "0"));

    private void Follow(string name, string served, params string[] versions)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 }) _edits.Follow(target, name, served, versions);
    }

    private static string Source(string moods, string asked, string modes = Modes, string types = "") => $$"""
        using System;
        using System.Collections.Generic;

        public enum Mood { {{moods}} }
        [Flags] public enum Mode : byte { {{modes}} }
        public enum Still { One, Two }
        public class Held<T> { public enum Kind { Thin, Thick } }
        {{types}}
        public static class EntryPoint
        {
            private static int Sum(string text) { var sum = 0; foreach (var character in text) sum = sum * 31 + character; return sum & 0xffff; }
            private static int Told<T>(T one, T other) where T : struct, Enum
            {
                var sum = Sum(one.ToString()) + Sum(Enum.GetName(one) ?? "null") * 5 + (Enum.IsDefined(one) ? 1 : 2) + (Enum.Parse<T>(one.ToString()).Equals(one) ? 100 : 200);
                foreach (var name in Enum.GetNames<T>()) sum = sum * 3 + Sum(name);
                foreach (var value in Enum.GetValues<T>()) sum = sum * 5 + Sum(value.ToString("D"));
                return sum + other.CompareTo(one);
            }
            private static int Boxed(object item) => Sum(item.ToString()!) + item.GetHashCode() + (item.Equals(item) ? 1 : 2);
            private static int Plain(Mood mood) => Sum(mood.ToString()) + Sum(mood.ToString("G")) * 3 + Sum($"it is {mood}") * 5;
            private static int Shown<T>(T value) => Sum(value!.ToString()!);
            private static int Written(Mode mode) => Sum(mode.ToString()) + Sum($"{mode:X}");
            private static int Named(Type type, object value)
            {
                var sum = Sum(Enum.GetName(type, value) ?? "null") + (Enum.IsDefined(type, value) ? 1 : 2) + Sum(Enum.Format(type, value, "G"));
                foreach (var name in Enum.GetNames(type)) sum = sum * 3 + Sum(name);
                return sum + Enum.GetValues(type).Length;
            }
            private static int Parsed(string text) => Enum.TryParse<Mood>(text, out var mood) ? (int)mood : 50;
            private static int Edit(int value) => {{asked}};
            public static int Run(int value)
            {
                var sum = 0;
                for (var number = -1; number < 9; number++)
                {
                    sum = sum * 7 + Plain((Mood)number) + Boxed((Mood)number) + Shown((Mood)number) + Told((Mood)number, Mood.Good) + Named(typeof(Mood), (Mood)number);
                    if (number >= 0) sum += Written((Mode)number) + Boxed((Mode)number);
                }
                sum += Parsed("Odd") + Parsed("Good") * 3 + Plain((Mood)value) + Shown(Still.Two) + Boxed(Held<int>.Kind.Thick) + Named(typeof(Still), Still.One);
                return Edit(value) + (sum & 0xffffff);
            }
        }
        """;
}
