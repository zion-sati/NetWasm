// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An added enum has names and values that code of the program asks for, and its objects answer with code that lists the enums.
public sealed class HotReloadAddedEnumTests(HotReloadProgramRunner programs)
{
    private const string Types = """
        public enum Mark { None, First, Second = 5, Third }
        [Flags] public enum Small : byte { None = 0, One = 1, Two = 2, High = 128, Both = One | Two }
        public enum Wide : long { Least = long.MinValue, Zero = 0, Same = 0, Most = long.MaxValue }
        """;
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddedEnums");

    // What a fresh build answers, for each underlying type and for flags.
    [Theory]
    [InlineData("Told(Mark.Second, Mark.None, (Mark)4)")]
    [InlineData("Told(Small.Both, Small.High | Small.One, (Small)4)")]
    [InlineData("Told(Wide.Most, Wide.Same, (Wide)(-3))")]
    public void AnswersAsInAFreshBuild(string asked) => Follow(asked, "last, last");

    // Each call is in a method of its own that the edit leaves as it is, and has a case for every enum.
    [Theory]
    [InlineData("Existing(Mark.Second, Mark.Third, typeof(Mark)) + Number(Mark.Third) + Taken(Mark.Second) + Cast<int>(Mark.Third) + AsKnown(Mark.Third)")]
    [InlineData("Existing(Small.One, Small.Both, typeof(Small)) + Short(Small.High)")]
    [InlineData("Existing(Wide.Least, Wide.Zero, typeof(Wide)) + Long(Wide.Most)")]
    public void CodeThatWasThereAnswersForIt(string asked) => Follow(asked, "last, last");

    [Theory]
    [InlineData("Boxed(Mark.Third) * 10 + Boxed((object)Small.Two)")]
    [InlineData("(int)(object)Mark.Second + (byte)(object)Small.High + (int)(Mark)(object)5")]
    [InlineData("Mark.First.CompareTo(Mark.Third) + (Small.Both.HasFlag(Small.Two) ? 10 : 20) + Mark.Third.GetHashCode()")]
    [InlineData("new Mark[] { Mark.First, Mark.Third }.Length + new List<Mark> { Mark.None, Mark.Third }.IndexOf(Mark.Third)")]
    [InlineData("((object)new[] { value } is Mark[] ? 1 : 2) + ((object)new Mark[1] is int[] ? 10 : 20) + ((object)new Mark[1] is Small[] ? 100 : 200) + ((object)new Mark[1] is IList<int> ? 1000 : 2000)")]
    [InlineData("$\"{Mark.Second}-{Small.Both:D}-{Wide.Zero:X}\".Length")]
    public void ItsObjectsAreTakenAsAFreshBuildTakesThem(string asked) => Follow(asked, "last, last");

    // Whole: the edit is the first to ask for the Type of the number.
    [Fact]
    public void OneOfANumberThatTheProgramHasNoTypeObjectOfIsNotServed()
    {
        const string Tiny = "public enum Tiny : sbyte { Least = -128, Zero = 0 }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, "Tiny", "whole, last", Source("", "0"), Source(Tiny, "Told(Tiny.Least, Tiny.Zero, (Tiny)4)"), Source(Tiny, "1000 + Told(Tiny.Least, Tiny.Zero, (Tiny)4)"));
    }

    [Theory]
    [InlineData("new Dictionary<Mark, int> { [Mark.Second] = value, [Mark.None] = 2 }[Mark.Second]", "last, last")]
    [InlineData("(EqualityComparer<Mark>.Default.Equals(Mark.First, Mark.First) ? 1 : 2) + Comparer<Mark>.Default.Compare(Mark.Third, Mark.First)", "last, last")]
    public void IsATypeArgument(string asked, string served) => Follow(asked, served);

    // A call of Equals or GetHashCode on any object has what enums answer in its place, also where the edit adds no enum.
    [Theory]
    [InlineData("sealed class")]
    [InlineData("class")]
    [InlineData("struct")]
    public void ComparisonsOfAnotherAddedTypeAreServedBesideThoseOfEnums(string kind)
    {
        const string Asked = "new List<Added> { new(), new() }.IndexOf(new()) + new Dictionary<Added, int> { [new()] = 4 }.Count";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, kind, "last, last", Source("", "0"), Source($"public {kind} Added {{ public int Value; }}", Asked), Source($"public {kind} Added {{ public int Value; }}", $"1000 + {Asked}"));
    }

    // The code unboxes what it is given for a number, and the edit is the first to give it an enum of that number.
    [Theory]
    [InlineData("{ Func<int, int> twice = Twice; return (int)twice.DynamicInvoke(number)!; }")]
    // A method with a filter is compiled whole where an edit writes it again. This one tests for the type first, so it is left as it is.
    [InlineData("{ try { if (number is Known known) return 1000 + (int)known; if (number is int some) return some; return number is Enum ? 2000 : 3000; } catch (Exception caught) when (caught is ArgumentException) { return 0; } }")]
    public void CodeThatWasThereTakesItForItsNumber(string body)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, body, "last, last", Passing("", "0"), Passing(Types, "Passed(Mark.Third) * 10 + Passed(Mark.First)"), Passing(Types, "1000 + Passed(Mark.Third)"));

        string Passing(string types, string asked) => $$"""
            using System;

            public enum Known { One, Two }
            {{types}}
            public static class EntryPoint
            {
                private static int Twice(int number) => number * 2;
                private static int Shown(object item) => item.ToString()!.Length + item.GetHashCode() + (item.Equals(item) ? 1 : 2);
                private static int Passed(object number) {{body}}
                private static int Edit(int value) => {{asked}};
                public static int Run(int value) => Edit(value) + Passed(value) + Passed(Known.Two) + Shown(Known.Two);
            }
            """;
    }

    // DynamicInvoke converts a number to a wider parameter, and the edit is the first to give it one of that type.
    [Theory]
    [InlineData("Passed(Tiny.Value)", "last, last")]
    // Whole: the program has no boxes of the number, so its type is new.
    [InlineData("Passed((short)value)", "whole, last")]
    public void ANarrowerOneIsConvertedToTheParameter(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, asked, served, Passing("", "0"), Passing("public enum Tiny : byte { Value = 200 }", asked), Passing("public enum Tiny : byte { Value = 200 }", "1000 + " + asked));

        static string Passing(string types, string asked) => $$"""
            using System;

            public enum Known : byte { One, Two }
            {{types}}
            public static class EntryPoint
            {
                private static long Twice(long number) => number * 2;
                private static int Shown(object item) => item.ToString()!.Length + item.GetHashCode() + (item.Equals(item) ? 1 : 2);
                private static int Passed(object number) { Func<long, long> twice = Twice; return (int)(long)twice.DynamicInvoke(number)!; }
                private static int Edit(int value) => {{asked}};
                public static int Run(int value) => Edit(value) + Passed(value) + Passed(Known.Two) + Shown(Known.Two);
            }
            """;
    }

    // The last compile warned of the method Described, which has the enum's text and which nobody edited. The values of an enum are
    // constants in the code that uses them, so one that changes needs a new start.
    [Theory]
    [InlineData("enum Known { One, Two, Three }", "Known.Three.ToString().Length", "last")]
    [InlineData("enum Known { One = 4, Two }", "Known.Two.ToString().Length + (int)Known.One", "restart")]
    public void AnEnumThatIsThereChanges(string changed, string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, asked, served, Source("", "0"), Source("", asked).Replace("enum Known { One, Two }", changed));
    }

    // The list has the enums of both edits, and code that only the second writes again reads the first's.
    [Fact]
    public void ALaterEditAddsAnother()
    {
        const string Later = "public enum Later : ushort { Alone = 9 }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, "another", "last, last, last", Source("", "0"), Source(Types, "Told(Mark.Second, Mark.None, (Mark)4)"),
                Source(Types + Later, "Told(Later.Alone, Later.Alone, (Later)4) + Told(Mark.Second, Mark.None, (Mark)4)"), Source(Types + Later, "Told(Small.Both, Small.High, (Small)4) + Boxed(Later.Alone)"));
        }
    }

    private void Follow(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, asked, served, Source("", "0"), Source(Types, asked), Source(Types, $"1000 + ({asked})"));
    }

    private static string Source(string types, string asked) => $$"""
        using System;
        using System.Collections.Generic;

        public enum Known { One, Two }
        public struct Seen { public int Side; }
        {{types}}
        public static class EntryPoint
        {
            private static int Sum(string text) { var sum = 0; foreach (var character in text) sum = sum * 31 + character; return sum & 0xffff; }
            private static int Told<T>(T one, T other, T unknown) where T : struct, Enum
            {
                var sum = Sum(one.ToString()) + Sum(unknown.ToString()) * 3 + Sum(Enum.GetName(one) ?? "null") * 5 + Sum(Enum.GetName(unknown) ?? "null") * 7;
                sum += (Enum.IsDefined(one) ? 1 : 2) + (Enum.IsDefined(unknown) ? 10 : 20) + (Enum.Parse<T>(one.ToString()).Equals(one) ? 100 : 200);
                sum += Enum.TryParse<T>("nothing", out _) ? 1000 : 2000;
                foreach (var name in Enum.GetNames<T>()) sum = sum * 3 + Sum(name);
                foreach (var value in Enum.GetValues<T>()) sum = sum * 5 + Sum(value.ToString("D")) + value.GetHashCode();
                sum += Sum(Enum.GetUnderlyingType(typeof(T)).Name) + Enum.GetValues(typeof(T)).Length + Sum(Enum.Format(typeof(T), other, "X"));
                return sum + other.CompareTo(one);
            }
            private static int Boxed(object item) => Sum(item.ToString()) + item.GetHashCode() + (item.Equals(item) ? 1 : 2) + (item is Enum ? 4 : 8) + (item is IComparable known ? known.CompareTo(item) + 16 : 32) + item.GetType().Name.Length;
            private static int Numbers(params object[] numbers) => numbers.Length;
            private static int Number(object number) => (int)number;
            private static int Short(object number) => (byte)number;
            private static int Long(object number) => (int)((long)number >> 40);
            private static T Cast<T>(object number) => (T)number;
            private static int AsKnown(object number) => (int)(Known)number;
            private static int Taken(object number) => System.Runtime.CompilerServices.Unsafe.Unbox<int>(number);
            private static int Names(Type type) { var sum = 0; foreach (var name in Enum.GetNames(type)) sum = sum * 3 + Sum(name); return sum & 0xffff; }
            private static int Name(Type type, object value) => Sum(Enum.GetName(type, value) ?? "null");
            private static int Values(Type type) { var sum = 0; foreach (var value in Enum.GetValues(type)) sum = sum * 3 + value.GetHashCode(); return sum & 0xffff; }
            private static int Defined(Type type, object value) => Enum.IsDefined(type, value) ? 1 : 2;
            private static int Under(Type type) => Sum(Enum.GetUnderlyingType(type).Name);
            private static int Formatted(Type type, object value) => Sum(Enum.Format(type, value, "D"));
            private static int Made(Type type) => Sum(Enum.ToObject(type, 2).ToString());
            private static int Parsed(Type type, string text) => Enum.Parse(type, text).GetHashCode() & 0xffff;
            private static int Shown(Enum value) => Sum(value.ToString());
            private static int Written(Enum value) => Sum(value.ToString("X"));
            private static int Hashed(Enum value) => value.GetHashCode() & 0xffff;
            private static int Coded(Enum value) => (int)value.GetTypeCode();
            private static int Ordered(Enum value, object other) => value.CompareTo(other);
            private static int Flagged(Enum value, Enum other) => value.HasFlag(other) ? 1 : 2;
            private static int Equaled(Enum value, object other) => value.Equals(other) ? 1 : 2;
            private static int Converted(IConvertible value) => (int)(value.ToInt64(null) >> 1);
            private static int ConvertedByDelegate(IConvertible value) { Func<IFormatProvider, long> convert = value.ToInt64; return (int)(convert(null) >> 1); }
            // Never runs, since the build answers no such query. It warns of it, so the edit would be compiled whole if this method were written again for the added enum.
            private static int Described(Known value) => typeof(Known).GetField(value.ToString()) is { } field && System.Reflection.CustomAttributeExtensions.GetCustomAttribute<ObsoleteAttribute>(field) is null ? 1 : 2;
            private static int Either(bool known, Enum other) => (int)(known ? (Enum)Known.One : other).GetTypeCode();
            private static int Existing(Enum one, Enum other, Type type) => Names(type) + Name(type, one) + Values(type) + Defined(type, other) + Under(type) + Formatted(type, one) + Made(type) + Parsed(type, other.ToString()) +
                Shown(one) + Written(other) + Hashed(other) + Coded(one) + Ordered(one, other) + Flagged(other, one) + Equaled(one, other) * 10 + Equaled(one, one) + Converted(other) + ConvertedByDelegate(one) + Either(false, one);
            private static int Lists() => new List<Known> { Known.One, Known.Two }.IndexOf(Known.Two) + new Dictionary<Known, int> { [Known.One] = 1 }[Known.One] +
                (EqualityComparer<Known>.Default.Equals(Known.One, Known.Two) ? 1 : 2) + Comparer<Known>.Default.Compare(Known.One, Known.Two) + (Known.One.HasFlag(Known.Two) ? 1 : 2) + $"{Known.One}:{Known.Two:D}".Length;
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + (value > 1000 ? Described(Known.Two) : 0) + Either(true, Known.Two) + Cast<int>(value) + AsKnown(Known.Two) + Told(Known.One, Known.Two, (Known)7) + Boxed(Known.Two) + Boxed(new Seen { Side = value }) + (int)(object)Known.Two + Lists() + Numbers(value, 1L, (byte)2, (ushort)3, typeof(long), typeof(byte), typeof(ushort)) + Number(value) + Short((byte)3) + Long(5L) + Taken(value) + Existing(Known.One, Known.Two, typeof(Known));
        }
        """;
}
