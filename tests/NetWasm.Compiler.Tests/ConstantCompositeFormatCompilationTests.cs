// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// string.Format of a constant format, called directly or through a method that passes its parameters on to it as
// each library's SR.Format does, writes what desktop .NET writes and carries only its arguments' own formatting:
// not string.Format's parser of item formats, nor every boxed number's formatting through ISpanFormattable.
public sealed class ConstantCompositeFormatCompilationTests
{
    private const string Types = """
        public static class Messages
        {
            public static string Format(string format, object? arg0) => string.Format(format, arg0);
            public static string Format(string format, object? arg0, object? arg1) => string.Format(format, arg0, arg1);
            public static string Format(string format, object? arg0, object? arg1, object? arg2) =>
                string.Format(format, arg0, arg1, arg2);
            public static string Format(IFormatProvider? provider, string format, object? arg0, object? arg1) =>
                string.Format(provider, format, arg0, arg1);
            public static string FormatMany(string format, params object?[]? args) =>
                args is null ? format : string.Format(format, args);
            // Not forwarders: a try around the call, and the arguments passed on in another order.
            public static string Guarded(string format, object? arg0)
            {
                try { return string.Format(format, arg0); }
                catch (FormatException) { throw; }
            }
            public static string Swapped(string format, object? arg0, object? arg1) => string.Format(format, arg1, arg0);
            // Nor are these: a call to another method, and a body that starts with something other than a parameter.
            public static string Concatenated(string format, object? arg0) => string.Concat(format, arg0);
            public static string Fixed(string format, object? arg0) => string.Format("{0:N1}", arg0);
            // Five forwarders deep, one more than the rewrite follows.
            public static string Deep1(string format, object? arg0) => Deep2(format, arg0);
            public static string Deep2(string format, object? arg0) => Deep3(format, arg0);
            public static string Deep3(string format, object? arg0) => Deep4(format, arg0);
            public static string Deep4(string format, object? arg0) => Deep5(format, arg0);
            public static string Deep5(string format, object? arg0) => string.Format(format, arg0);
        }

        // Shaped as CoreLib's SR.Format under System.Resources.UseSystemResourceKeys: the key and its objects joined by ", ".
        public static class Keys
        {
            public static string Join(string key, object? arg0) => string.Join(", ", key, arg0);
            public static string Join(string key, object? arg0, object? arg1) => string.Join(", ", key, arg0, arg1);
            public static string Join(string key, object? arg0, object? arg1, object? arg2) => string.Join(", ", key, arg0, arg1, arg2);
            // Its params overload: the key, then the array joined by ", ".
            public static string Many(string key, params object?[]? args)
            {
                if (args != null)
                {
                    return key + ", " + string.Join(", ", args);
                }
                return key;
            }
            // Not joins of keys: another separator.
            public static string Semicolons(string key, object? arg0) => string.Join("; ", key, arg0);
            public static string Elements(string key, params object?[]? args) => args is null ? key : key + "; " + string.Join("; ", args);
        }

        // Its ToString() and its formatted text differ: string.Join writes ToString().
        public sealed class Both : IFormattable
        {
            public override string ToString() => "plain";
            public string ToString(string? format, IFormatProvider? provider) => "formatted";
        }

        public sealed class IntegerFormatter : IFormatProvider, ICustomFormatter
        {
            public object? GetFormat(Type? formatType) => formatType == typeof(ICustomFormatter) ? this : null;
            public string Format(string? format, object? arg, IFormatProvider? formatProvider) => arg is int i ? "#" + i + format : null!;
        }

        // A static virtual method shaped like a forwarder, whose default body forwards and whose override does not.
        public interface IShows { static virtual string Show(string format, object? arg0) => string.Format(format, arg0); }
        public struct OwnShow : IShows { public static string Show(string format, object? arg0) => "own"; }
        public struct DefaultShow : IShows { }
        public static class Shows
        {
            public static string Show<T>(object? arg0) where T : IShows => T.Show("<{0}>", arg0);
        }

        public sealed class Formattable(int value) : IFormattable
        {
            public string ToString(string? format, IFormatProvider? formatProvider) => "F" + value + ":" + format;
            public override string ToString() => "plain";
        }

        public class Base
        {
            public override string ToString() => "base";
        }

        public sealed class Derived : Base, IFormattable
        {
            public string ToString(string? format, IFormatProvider? formatProvider) => "derived:" + format;
        }

        public sealed class Plain
        {
            public override string ToString() => "pl";
        }

        // Counts the times string.Format reads it: once per hole that names it, never when no hole does.
        public sealed class Counted
        {
            public static int Reads;
            public override string ToString() => "c" + ++Reads;
        }

        public class Chain
        {
            public override string ToString() => "chain";
        }

        public class Middle : Chain
        {
        }

        public sealed class Leaf : Middle, IFormattable
        {
            public string ToString(string? format, IFormatProvider? formatProvider) => "leaf:" + format;
        }

        public class Root
        {
            public override string ToString() => "root";
        }

        public sealed class Generic<T> : Root, IFormattable
        {
            public string ToString(string? format, IFormatProvider? formatProvider) => "generic:" + (default(T) is int ? "int:" : "other:") + format;
        }

        public static class Outer
        {
            public class NestedBase
            {
                public override string ToString() => "nested";
            }

            public sealed class Nested : NestedBase, IFormattable
            {
                public string ToString(string? format, IFormatProvider? formatProvider) => "nested:" + format;
            }
        }

        public readonly struct Point(int x)
        {
            public override string ToString() => "P" + x;
        }

        public sealed class Thrower
        {
            public override string ToString() => throw new InvalidOperationException();
        }

        // Counts the times a call asks it for a formatter.
        public sealed class Asked : IFormatProvider
        {
            public static int Times;
            public object? GetFormat(Type? formatType)
            {
                Times++;
                return null;
            }
        }

        // What a builder holds after an append, and how the append failed if it did.
        public static class Appends
        {
            // As AggregateException.ToString writes an inner exception's header, by callvirt on a builder it is given.
            public static int Header(System.Text.StringBuilder builder, int index) =>
                builder.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "(Inner Exception #{0}) ", index).Length;

            public static string Outcome(System.Text.StringBuilder builder, Action<System.Text.StringBuilder> append)
            {
                try
                {
                    append(builder);
                    return builder.ToString();
                }
                catch (ArgumentOutOfRangeException)
                {
                    return builder + "!range";
                }
                catch (InvalidOperationException)
                {
                    return builder + "!op";
                }
            }
        }

        [Flags] public enum Permission : byte { None = 0, Read = 1, Write = 2, Execute = 4, ReadWrite = Read | Write }
        public enum Signed : long { Min = long.MinValue, MinusOne = -1, Zero = 0, Max = long.MaxValue }
        public enum Small : sbyte { Low = -5, High = 7 }
        [Flags] public enum Wide : ulong { LowBit = 1, HighBit = 0x8000000000000000 }
        public enum Ordinary { First, Second, Tenth = 10 }
        public enum Short : ushort { One = 1, Top = ushort.MaxValue }
        """;

    public static TheoryData<bool, WasmTarget> Targets => new()
    {
        { false, WasmTarget.Wasm32 },
        { true, WasmTarget.Wasm32 },
        { true, WasmTarget.Wasm64 },
    };

    // The format, the arguments as the fixture writes them for an input of 42, and the same arguments on desktop.
    private static readonly (string Format, string Arguments, object?[] Desktop)[] DesktopCases =
    [
        ("n={0} [{0,5}] [{0,-4}] {{x}} }}", "input", [42]),
        ("{0:X4} {0:x} {0:X} {1:X2} {2:x8} {0,6:X}|{0,-6:x2}|", "input, (byte)200, -input", [42, (byte)200, -42]),
        ("{0:X}|{1:X}|{2:X}", "(sbyte)-input, (short)-input, -(long)input", [(sbyte)-42, (short)-42, -42L]),
        ("{0:x}|{1:X1}|{2:X0}|{2}", "(ushort)input, (uint)input, (ulong)0", [(ushort)42, 42u, 0UL]),
        ("{0} {1} {2}", "(short)-3, (long)input * 1000000000L, 'c'", [(short)-3, 42_000_000_000L, 'c']),
        ("{0}|{0:D}|{0:G}|{1:X}", "(DayOfWeek)(input % 7), 'q'", [DayOfWeek.Sunday, 'q']),
        ("[{0}] [{0,3}] [{0,-2}]", "(object?)null", [null]),
        ("<{0}>", "input > 40 ? \"big\" : null", ["big"]),
        ("<{0}>", "input > 50 ? \"big\" : null", [null]),
        ("{0:N2}|{1:F1}|{2:0.00}|{1}", "input * 1.5, 2.25, (decimal)input / 8", [63.0, 2.25, 5.25m]),
        ("{{}}", "input", [42]),
        ("{0}|{1}|{1,6}", "input > 0, 2.5f", [true, 2.5f]),
        ("{0}|{0:abc}|{0,8}", "new Formattable(input)", [new Formattable(42)]),
        ("{0}|{0:q}", "(Base)new Derived()", [new Derived()]),
        ("{0}|{0:q}", "new Base()", [new Base()]),
        ("{0,-4}|{0:zz}|{0,3}", "new Plain()", [new Plain()]),
        ("{0,4}|{0}", "new Point(input)", [new Point(42)]),
        ("{0}|{0:m}|{1}", "(Chain)new Leaf(), new Middle()", [new Leaf(), new Middle()]),
        ("{0}|{0:g}|{1:g}", "(Root)new Generic<int>(), new Root()", [new Generic<int>(), new Root()]),
        ("{0}|{0:n}|{1}", "(Outer.NestedBase)new Outer.Nested(), new Outer.NestedBase()", [new Outer.Nested(), new Outer.NestedBase()]),
        ("{0}|{1}|{0:X}", "(int?)input, (int?)null", [42, null]),
        ("{0}|{1}|{0}", "\"text\", input", ["text", 42]),
        ("{2}{1}{0}", "'a', \"b\", 3", ['a', "b", 3]),
        ("{0,300}|{1}|{0,-280}|", "input, new string('y', 700)", [42, new string('y', 700)]),
        // What the encoded format keeps: escaped braces beside holes, spaces in a hole, an empty item format,
        // text past the first 256 characters, and alignments at either end of the encoding and past them.
        ("{0 , -4 :x}|{{{0}}}|{0}}}|{0:}|}}", "input", [42]),
        ("\u00FC{0}\u20AC{0,3}\uD834\uDD1E{{", "input", [42]),
        ("[{0,2047}]|[{0,-2048}]", "input", [42]),
        ("[{0,2048}]|[{0,-2049}]", "input", [42]),
        // Holes that are all strings, with no alignment or item format, which StringCompositeFormat writes:
        // escaped braces around and between them, holes out of order and repeated, null, empty and long strings,
        // an argument no hole names, and text beyond Latin-1.
        ("{{{0}}}|}}{0}{{|{1}{0}{1}", "\"ab\", input > 0 ? \"c\" : null", ["ab", "c"]),
        ("{2}-{1}-{0}", "\"x\", input > 50 ? \"y\" : null, new string('z', 300)", ["x", null, new string('z', 300)]),
        ("[{0}]", "input > 0 ? string.Empty : \"n\"", [""]),
        ("lead {1} tail", "\"unused\", \"used\"", ["unused", "used"]),
        ("\u00FC{0}\uD834\uDD1E{0}", "input.ToString()", ["42"]),
        ("{0}", "(string?)null", [null]),
        // A string hole with an item format or an alignment stays TypedCompositeFormat's.
        ("{0:X}|{0,4}|{0,-3}|", "\"s\"", ["s"]),
        // Integer holes beside string and class holes, which StringCompositeFormat writes through ToString().
        ("{0} at {1} of {2}", "-input, (byte)input, new Plain()", [-42, (byte)42, new Plain()]),
        ("{0}|{1}|{2}", "long.MinValue + input, (ulong)input * 1000000000000UL, (nint)(-input)", [long.MinValue + 42, 42_000_000_000_000UL, (nint)(-42)]),
        ("{1}<{0}>", "(short)-input, new Plain()", [(short)-42, new Plain()]),
        ("{0}{0}|{1}", "(sbyte)-input, new Plain()", [(sbyte)-42, new Plain()]),
    ];

    [Theory]
    [MemberData(nameof(Targets))]
    public void FormatsAsDesktopDoes(bool optimize, WasmTarget target)
    {
        var checks = new StringBuilder();
        var count = 0;
        foreach (var (format, arguments, desktop) in DesktopCases)
        {
            var expected = string.Format(CultureInfo.InvariantCulture, format, desktop);
            Check($"string.Format({Quote(format)}, {arguments})", expected);
            Check($"Messages.Format({Quote(format)}, {arguments})", expected);
        }
        // With a provider: the invariant culture, and a custom formatter that writes integers itself and leaves the rest,
        // which string.Format then formats as it would without one.
        foreach (var (format, arguments, desktop) in new (string, string, object?[])[]
        {
            ("{0} (0x{0:x4}) [{0,6}]", "input", [42]),
            ("{0}|{1}|{0:X}|{1,5}", "input, 2.5", [42, 2.5]),
            ("{0}|{1:N1}|{1}", "\"s\", 2.25", ["s", 2.25]),
        })
        {
            Check($"string.Format(System.Globalization.CultureInfo.InvariantCulture, {Quote(format)}, {arguments})",
                string.Format(CultureInfo.InvariantCulture, format, desktop));
            Check($"string.Format(new IntegerFormatter(), {Quote(format)}, {arguments})",
                string.Format(new IntegerFormatter(), format, desktop));
        }
        Check("Messages.Format(new IntegerFormatter(), \"<{0,5}|{1}>\", input, 'c')",
            string.Format(new IntegerFormatter(), "<{0,5}|{1}>", 42, 'c'));
        // Four to eight arguments in a params array, built where the call is, through a forwarder or not; an array of
        // nine, or one built ahead of the call, stays string.Format's.
        foreach (var (format, arguments, desktop) in new (string, string, object?[])[]
        {
            ("{0}|{1}|{2}|{3:X2}", "input, 'c', \"s\", (byte)input", [42, 'c', "s", (byte)42]),
            ("{7}{6}{5}{4}{3}{2}{1}{0}", "1, 2L, 3.5, '4', \"5\", (short)6, input > 3 ? \"x\" : null, input", [1, 2L, 3.5, '4', "5", (short)6, "x", 42]),
            ("{0}{1}{2}{3}{4}{5}{6}{7}{8}", "1, 2, 3, 4, 5, 6, 7, 8, input", [1, 2, 3, 4, 5, 6, 7, 8, 42]),
            ("{7,5}|{0,-3}|{6:x}", "1, 2, 3, 4, 5, 6, input, input", [1, 2, 3, 4, 5, 6, 42, 42]),
        })
        {
            var expected = string.Format(CultureInfo.InvariantCulture, format, desktop);
            Check($"Messages.FormatMany({Quote(format)}, {arguments})", expected);
            Check($"string.Format({Quote(format)}, new object?[] {{ {arguments} }})", expected);
            Check($"string.Format(System.Globalization.CultureInfo.InvariantCulture, {Quote(format)}, new object?[] {{ {arguments} }})", expected);
        }
        Check("((Func<object?[], string>)(parts => string.Format(\"{0}-{3}\", parts)))(new object?[] { 1, 2, 3, input })", "1-42");
        // ToString() is read once for each hole that names its argument, and not for an argument no hole names.
        Check("string.Format(\"{1}|{0}\", new Counted(), \"x\") + Counted.Reads", "x|c11");
        Check("string.Format(\"{1}\", new Counted(), \"y\") + Counted.Reads", "y1");
        Check("string.Format(\"{0}{0}\", new Counted()) + Counted.Reads", "c2c33");
        // A format the call does not alone read keeps its text for the other reader.
        checks.AppendLine("string f;");
        Check("string.Format(f = \"{0,5}|\", input) + f", "   42|{0,5}|");
        Check("Messages.Format(f = \"<{0:x}>\", input) + f", "<2a><{0:x}>");
        // A format that is no constant keeps string.Format, and one that string.Format rejects still throws.
        Check("string.Format(input > 0 ? \"a{0}\" : \"b{0}\", input)", "a42");
        // A native integer's hexadecimal digits are its target's width: four bytes on wasm32, eight on wasm64.
        var width = target == WasmTarget.Wasm64 ? 16 : 8;
        Check("string.Format(\"{0:X}|{1:x4}|{1:X}\", (nint)(-input), (nuint)input)",
            new string('F', width - 2) + "D6|002a|2A");
        foreach (var rejected in new[] { "{0", "{1}", "}", "{0:{}" })
        {
            count++;
            checks.AppendLine(CultureInfo.InvariantCulture,
                $$"""try { _ = Messages.Format({{Quote(rejected)}}, input); return -{{count}}; } catch (FormatException) { }""");
        }

        Assert.Equal(count, Execute(checks.ToString(), count, optimize, target));

        void Check(string expression, string expected)
        {
            count++;
            checks.AppendLine(CultureInfo.InvariantCulture, $$"""if ({{expression}} != {{Quote(expected)}}) return -{{count}};""");
        }
    }

    // StringBuilder.AppendFormat with a constant format writes what desktop's does: the text of every string.Format
    // case, with or without a provider or a custom formatter, after what the builder held; the builder itself as the
    // result; a null builder's NullReferenceException after the arguments are read, before the provider is asked for a
    // formatter or any argument is formatted; and, where an append fails, what desktop's had written by then, as each
    // literal run, escaped brace and finished hole is appended in turn. A hole's text that fits the free space of the
    // builder's current chunk is written there past MaxCapacity, as desktop's TryFormat into that space does.
    [Theory]
    [MemberData(nameof(Targets))]
    public void AppendsAsDesktopDoes(bool optimize, WasmTarget target)
    {
        var checks = new StringBuilder();
        var count = 0;
        foreach (var (format, arguments, desktop) in DesktopCases)
        {
            Check($"new System.Text.StringBuilder(\"<\").AppendFormat({Quote(format)}, {arguments}).Append('>').ToString()",
                "<" + string.Format(CultureInfo.InvariantCulture, format, desktop) + ">");
        }
        foreach (var (format, arguments, desktop) in new (string, string, object?[])[]
        {
            ("{0} (0x{0:x4}) [{0,6}]", "input", [42]),
            ("{0}|{1}|{0:X}|{1,5}", "input, 2.5", [42, 2.5]),
            ("{0}|{1:N1}|{1,-6}|{2}", "\"s\", 2.25, new Plain()", ["s", 2.25, new Plain()]),
            // Arguments no hole names, as a resource key's format under System.Resources.UseSystemResourceKeys names none.
            ("[{1}]", "input, \"s\"", [42, "s"]),
            ("Key_Name {{0}}", "input", [42]),
        })
        {
            Check($"new System.Text.StringBuilder().AppendFormat(System.Globalization.CultureInfo.InvariantCulture, {Quote(format)}, {arguments}).ToString()",
                string.Format(CultureInfo.InvariantCulture, format, desktop));
            Check($"new System.Text.StringBuilder().AppendFormat(new IntegerFormatter(), {Quote(format)}, {arguments}).ToString()",
                string.Format(new IntegerFormatter(), format, desktop));
        }
        foreach (var (format, arguments, desktop) in new (string, string, object?[])[]
        {
            ("{0}|{1}|{2}|{3:X2}", "input, 'c', \"s\", (byte)input", [42, 'c', "s", (byte)42]),
            ("{7,5}|{0,-3}|{6:x}", "1, 2, 3, 4, 5, 6, input, input", [1, 2, 3, 4, 5, 6, 42, 42]),
            ("{0}{1}{2}{3}{4}{5}{6}{7}{8}", "1, 2, 3, 4, 5, 6, 7, 8, input", [1, 2, 3, 4, 5, 6, 7, 8, 42]),
        })
        {
            var expected = string.Format(CultureInfo.InvariantCulture, format, desktop);
            Check($"new System.Text.StringBuilder().AppendFormat({Quote(format)}, new object?[] {{ {arguments} }}).ToString()", expected);
            Check($"new System.Text.StringBuilder().AppendFormat(System.Globalization.CultureInfo.InvariantCulture, {Quote(format)}, new object?[] {{ {arguments} }}).ToString()", expected);
        }
        checks.AppendLine("System.Text.StringBuilder b;");
        Check("((b = new System.Text.StringBuilder()).AppendFormat(\"{0}\", input) == b ? \"same\" : \"other\")", "same");
        Check("new System.Text.StringBuilder().AppendFormat(\"{1}|{0}\", new Counted(), \"x\").ToString() + Counted.Reads", "x|c11");
        // A builder at MaxCapacity takes the text before an escaped brace, then fails on the brace.
        Outcome("new System.Text.StringBuilder(2, 2)", "\"ab{{{0}\", input", new StringBuilder(2, 2), b => b.AppendFormat(CultureInfo.InvariantCulture, "ab{{{0}", 42));
        Outcome("new System.Text.StringBuilder(2, 3)", "\"ab{{c{0}\", input", new StringBuilder(2, 3), b => b.AppendFormat(CultureInfo.InvariantCulture, "ab{{c{0}", 42));
        // A hole that throws leaves the text before it.
        Outcome("new System.Text.StringBuilder()", "\"ab{0}cd{{{1}ef\", input, new Thrower()", new StringBuilder(),
            b => b.AppendFormat(CultureInfo.InvariantCulture, "ab{0}cd{{{1}ef", 42, new Thrower()));
        // Five characters in two chunks of four, MaxCapacity six: a hole's text that fits the three free characters is
        // written there past MaxCapacity, with no room left for padding; one that does not fit fails.
        foreach (var (format, arguments, desktop) in new (string, string, object?[])[]
        {
            ("{0}", "input * 3", [126]),
            ("{0,-5}", "input * 3", [126]),
            ("{0,5}", "input * 3", [126]),
            ("{0:X}|", "input", [42]),
            ("{0:x}", "input * 1000", [42000]),
            ("{0}", "input * 1000", [42000]),
            ("{0}", "\"xyz\"", ["xyz"]),
            ("{0}", "(DayOfWeek)(input % 7)", [DayOfWeek.Sunday]),
        })
        {
            Outcome("new System.Text.StringBuilder(4, 6).Append(\"abcde\")", $"{Quote(format)}, {arguments}",
                new StringBuilder(4, 6).Append("abcde"), b => b.AppendFormat(CultureInfo.InvariantCulture, format, desktop));
        }
        count++;
        checks.AppendLine(CultureInfo.InvariantCulture, $$"""
            {
                var none = input > 0 ? null : new System.Text.StringBuilder();
                var read = 0;
                var reads = Counted.Reads;
                try { none!.AppendFormat("{0}{1}", new Counted(), read = input); return -{{count}}; }
                catch (NullReferenceException) { if (read != input || Counted.Reads != reads) return -{{count}}; }
                try { none!.AppendFormat(new Asked(), "{0}", read = input + 1); return -{{count}}; }
                catch (NullReferenceException) { if (read != input + 1 || Asked.Times != 0) return -{{count}}; }
            }
            """);

        Assert.Equal(count, Execute(checks.ToString(), count, optimize, target));

        void Check(string expression, string expected)
        {
            count++;
            checks.AppendLine(CultureInfo.InvariantCulture, $$"""if ({{expression}} != {{Quote(expected)}}) return -{{count}};""");
        }

        void Outcome(string builder, string appendArguments, StringBuilder desktopBuilder, Action<StringBuilder> desktopAppend) =>
            Check($"Appends.Outcome({builder}, b => b.AppendFormat({appendArguments}))", DesktopOutcome(desktopBuilder, desktopAppend));
    }

    // AggregateException.ToString appends each inner exception's header through AppendFormat with a constant format,
    // which reaches neither AppendFormat's parser nor the general number formatter for the boxed index; nor does an
    // AppendFormat of a program's own, and one whose format is not a constant keeps AppendFormat.
    [Theory]
    [InlineData("((object)(input > 0 ? new AggregateException() : new object())).ToString().Length", false)]
    [InlineData("new System.Text.StringBuilder().AppendFormat(\"i={0} [{0,4}] {1:x2}\", input, (byte)input).Length", false)]
    [InlineData("new System.Text.StringBuilder().AppendFormat(System.Globalization.CultureInfo.InvariantCulture, \"{0} {1}\", input, \"s\").Length", false)]
    [InlineData("Appends.Header(new System.Text.StringBuilder(), input)", false)]
    [InlineData("new System.Text.StringBuilder().AppendFormat(input > 0 ? \"a{0}\" : \"b{0}\", input).Length", true)]
    public void ConstantAppendFormatsReachNoParser(string expression, bool parser)
    {
        var reached = ReachedMethods($"public static int Run(int input) => {expression};");

        Assert.Equal(parser, reached.Contains("System.Text.StringBuilder::AppendFormat"));
        Assert.Equal(!parser, reached.Contains("System.Text.TypedCompositeFormat::AppendFormat"));
        Assert.Equal(parser, reached.Any(static method => method is "System.Number::ParseFormatSpecifier" or "System.Number::FindSection"));
    }

    // An argument no hole names is never formatted, so its hole type reaches none of its formatting: not the integer
    // formatter, nor for a class its ToString(); the same call naming it does.
    [Theory]
    [InlineData("new System.Text.StringBuilder().AppendFormat(System.Globalization.CultureInfo.InvariantCulture, \"Key_Name\", input).Length", "System.Number::TryFormatInt32WithoutFormat", false)]
    [InlineData("new System.Text.StringBuilder().AppendFormat(System.Globalization.CultureInfo.InvariantCulture, \"Key_Name {0}\", input).Length", "System.Number::TryFormatInt32WithoutFormat", true)]
    [InlineData("string.Format(System.Globalization.CultureInfo.InvariantCulture, \"Key_Name {{0}}\", input, new Plain()).Length", "Plain::ToString", false)]
    [InlineData("string.Format(System.Globalization.CultureInfo.InvariantCulture, \"Key_Name {1}\", input, new Plain()).Length", "Plain::ToString", true)]
    public void ArgumentsNoHoleNamesAreNotFormatted(string expression, string formatting, bool named)
    {
        var reached = ReachedMethods($"public static int Run(int input) => {expression};");

        Assert.Contains(reached, static method => method.StartsWith("System.Text.TypedCompositeFormat::", StringComparison.Ordinal));
        Assert.Equal(named, reached.Contains(formatting));
    }

    // Every format the parser's pieces make that string.Format formats with three integers writes what desktop .NET
    // writes, read from its encoding by the compiled TypedCompositeFormat.
    [Theory]
    [MemberData(nameof(Targets))]
    public void EncodedFormatsFormatAsDesktopDoes(bool optimize, WasmTarget target)
    {
        var pieces = CompositeFormatParserTests.Pieces.Where(static piece => !piece.Contains("00000", StringComparison.Ordinal) &&
            !piece.Contains("99999", StringComparison.Ordinal)).ToArray();
        var checks = new StringBuilder();
        var count = 0;
        foreach (var first in pieces)
        {
            foreach (var second in pieces)
            {
                var format = first + second;
                string expected;
                try
                {
                    expected = string.Format(CultureInfo.InvariantCulture, format, 42, (byte)42, -42);
                }
                catch (FormatException)
                {
                    continue;
                }
                count++;
                checks.AppendLine(CultureInfo.InvariantCulture,
                    $$"""if (string.Format({{Quote(format)}}, input, (byte)input, -input) != {{Quote(expected)}}) return -{{count}};""");
            }
        }
        Assert.True(count > 500);

        Assert.Equal(count, Execute(checks.ToString(), count, optimize, target));
    }

    // An enum hole writes what desktop .NET writes for it, as idiomatic code meets it in a composite format, through a
    // forwarder, in an interpolated string and by ToString: named, combined and undefined values of flags and plain
    // enums over every underlying width, with each standard format letter in both cases and with alignment.
    [Theory]
    [MemberData(nameof(Targets))]
    public void EnumHolesFormatAsDesktopDoes(bool optimize, WasmTarget target)
    {
        (string Source, Enum Desktop)[] values =
        [
            ("Permission.None", Permission.None), ("Permission.Read", Permission.Read),
            ("Permission.ReadWrite", Permission.ReadWrite), ("(Permission.Read | Permission.Execute)", Permission.Read | Permission.Execute),
            ("(Permission)8", (Permission)8), ("(Permission)9", (Permission)9), ("(Permission)255", (Permission)255),
            ("Signed.Min", Signed.Min), ("Signed.MinusOne", Signed.MinusOne), ("Signed.Max", Signed.Max), ("(Signed)(-7)", (Signed)(-7)),
            ("Small.Low", Small.Low), ("(Small)(-128)", (Small)(-128)),
            ("(Wide.LowBit | Wide.HighBit)", Wide.LowBit | Wide.HighBit), ("(Wide)6", (Wide)6),
            ("Ordinary.Tenth", Ordinary.Tenth), ("(Ordinary)7", (Ordinary)7), ("(Ordinary)(-1)", (Ordinary)(-1)),
            ("Short.Top", Short.Top), ("(Short)2", (Short)2),
        ];
        string[] formats = ["", "G", "g", "D", "d", "X", "x", "F", "f"];
        var checks = new StringBuilder();
        var count = 0;
        foreach (var (source, desktop) in values)
        {
            foreach (var format in formats)
            {
                var item = format.Length == 0 ? "" : ":" + format;
                foreach (var alignment in format is "" or "X" or "F" ? new[] { "", ",14", ",-14" } : [""])
                {
                    var hole = "{0" + alignment + item + "}";
                    var expected = string.Format(CultureInfo.InvariantCulture, "<" + hole + ">", desktop);
                    Check($"string.Format({Quote("<" + hole + ">")}, {source})", expected);
                    Check($"Messages.Format({Quote("<" + hole + ">")}, {source})", expected);
                    Check($"$\"<{{{source}{alignment}{item}}}>\"", expected);
                }
                if (format.Length != 0)
                {
                    Check($"({source}).ToString({Quote(format)})", desktop.ToString(format));
                }
            }
        }

        Assert.Equal(count, Execute(checks.ToString(), count, optimize, target));

        void Check(string expression, string expected)
        {
            count++;
            checks.AppendLine(CultureInfo.InvariantCulture, $$"""if ({{expression}} != {{Quote(expected)}}) return -{{count}};""");
        }
    }

    // A static virtual method answers by the type its call is constrained to, not by the interface's default body, even
    // when that body forwards and the call passes a constant format. At O3 and Oz the constant-call evaluator reads
    // Show<OwnShow>'s body, constrained. prefix and all, through the same rules.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void StaticVirtualFormatMethodsAnswerByTheirConstrainedType(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource(
            "StaticVirtualFormats",
            $$"""
            using System;
            {{Types}}
            public static class EntryPoint
            {
                public static int Run(int input) =>
                    (Shows.Show<OwnShow>(7) == "own" ? 1 : 0) + (Shows.Show<DefaultShow>(7) == "<7>" ? 2 : 0) +
                    (Shows.Show<OwnShow>(input) == "own" ? 4 : 0) + (Shows.Show<DefaultShow>(input) == "<42>" ? 8 : 0);
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        Assert.Equal(15, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // Each format here is a constant whose holes the rewrite types: none reaches string.Format's parser of composite
    // formats, and only a hole with an item format other than hexadecimal reaches its argument's format parser. A
    // format that is no constant, or one whose alignment its encoding cannot hold, keeps string.Format: the negative
    // controls.
    [Theory]
    [InlineData("string.Format(\"i={0} [{0,4}] [{0,-3}]\", input)", false, false)]
    [InlineData("Messages.Format(\"i={0} t={1}\", input, typeof(int))", false, false)]
    [InlineData("Messages.Format(\"{0} {1} {2}\", \"s\", input > 3 ? \"x\" : null, input.GetType())", false, false)]
    [InlineData("string.Format(\"{0:X4} {1:x2} {2:X}\", input, (byte)input, (long)input)", false, false)]
    [InlineData("Messages.Format(\"{0} {1} {2}\", (short)input, 'c', input > 0)", false, false)]
    [InlineData("string.Format(\"{0} {1}\", new[] { \"a\", \"b\" }[input & 1], input > 3 ? new[] { \"c\" }[0] : null)", false, false)]
    [InlineData("string.Format(System.Globalization.CultureInfo.InvariantCulture, \"{0} (0x{0:x4})\", input)", false, false)]
    [InlineData("Messages.FormatMany(\"{0} {1} {2} {3:x2}\", input, 'c', \"s\", (byte)input)", false, false)]
    [InlineData("string.Format(\"{0:N2}\", input)", false, true)]
    [InlineData("string.Format(input > 0 ? \"a{0}\" : \"b{0}\", input)", true, true)]
    [InlineData("string.Format(\"[{0,2047}]\", input)", false, false)]
    [InlineData("string.Format(\"[{0,-2049}]\", input)", true, true)]
    [InlineData("Messages.Guarded(\"{0:N2}\", input)", true, true)]
    [InlineData("Messages.Swapped(\"{0} {1:N2}\", input, input)", true, true)]
    [InlineData("Messages.Concatenated(\"{0:N2}\", input) + string.Format(\"{0}\", input)", false, false)]
    [InlineData("Messages.Fixed(\"{0}\", input)", false, true)]
    [InlineData("Messages.Deep1(\"{0}\", input)", true, true)]
    public void ConstantFormatsReachOnlyTheirArgumentsFormatting(string expression, bool compositeParser, bool formatParser)
    {
        var reached = ReachedMethods($"public static int Run(int input) => ({expression}).Length;");

        Assert.Equal(compositeParser, reached.Contains("System.Text.ValueStringBuilder::AppendFormatHelper"));
        Assert.Equal(formatParser, reached.Any(static method => method is "System.Number::ParseFormatSpecifier" or "System.Number::FindSection"));
        Assert.DoesNotContain(reached, static method => method.StartsWith("System.Number::FormatDouble", StringComparison.Ordinal) ||
            method.StartsWith("System.Number::FormatFloat", StringComparison.Ordinal) || method.StartsWith("System.Decimal", StringComparison.Ordinal));
    }

    // A format whose holes are strings, ToString-only classes (each named once) or primitive integers, with no alignment
    // or item format, given no provider and at most three arguments, is written by StringCompositeFormat without
    // CompositeFormatBuilder; an alignment, an item format, a provider (which may carry a custom formatter), a fourth
    // argument, a class named twice, a char or a boxed object keeps TypedCompositeFormat.
    [Theory]
    [InlineData("string.Format(\"String '{0}' was not recognized.\", input > 0 ? \"t\" : null)", true)]
    [InlineData("Messages.Format(\"{1}: {0} ({2})\", \"a\", input.ToString(), new string('c', input))", true)]
    [InlineData("string.Format(\"{{{0}}}\", (string?)null)", true)]
    [InlineData("string.Format(\"[{0,4}]\", \"s\")", false)]
    [InlineData("string.Format(\"[{0:x}]\", \"s\")", false)]
    [InlineData("string.Format(System.Globalization.CultureInfo.InvariantCulture, \"[{0}]\", \"s\")", false)]
    [InlineData("Messages.FormatMany(\"{0}{1}{2}{3}\", \"a\", \"b\", \"c\", \"d\")", false)]
    [InlineData("string.Format(\"{0} {1}\", \"s\", input)", true)]
    [InlineData("Messages.Format(\"{0} of {1}\", input, typeof(int))", true)]
    [InlineData("string.Format(\"{0}|{1}|{2}\", (long)input, (nuint)input, new Plain())", true)]
    [InlineData("string.Format(\"{0}{0}\", new Plain())", false)]
    [InlineData("string.Format(\"{0} {1}\", 'c', \"s\")", false)]
    [InlineData("string.Format(\"{0:X2}\", input)", false)]
    [InlineData("string.Format(\"{0}\", (object)input)", true)]
    [InlineData("string.Format(\"{0}\", input > 0 ? (object)input : \"s\")", false)]
    public void StringHolesNeedNoCompositeFormatBuilder(string expression, bool stringsOnly)
    {
        // Which helper the call became, read from Run's own calls at O0 (no inlining hides them): CoreLib's error
        // messages reach both helpers in most programs.
        var calls = RunCalls($"public static int Run(int input) => ({expression}).Length;");

        Assert.Equal(stringsOnly, calls.Any(static method => method.StartsWith("System.Text.StringCompositeFormat::", StringComparison.Ordinal)));
        Assert.Equal(!stringsOnly, calls.Any(static method => method.StartsWith("System.Text.TypedCompositeFormat::", StringComparison.Ordinal)));
        Assert.DoesNotContain("System.Text.ValueStringBuilder::AppendFormatHelper",
            ReachedMethods($"public static int Run(int input) => ({expression}).Length;"));
    }

    // Under System.Resources.UseSystemResourceKeys (the SDK's default) CoreLib's messages are the key and each argument's
    // ToString() joined by ", ", as desktop writes them with the switch on (the text here is desktop's): an argument
    // check's message names its parameter and value, a format error its offset and reason, a null parameter name
    // nothing, a value it holds as an object (a double here) its ToString(). A method shaped as SR.Format then is writes
    // the same text whether its call is rewritten (a key with braces, a null, a class, a char, a double, an enum, a type
    // whose formatted text is not its ToString()) or not (another separator). So does its params overload, given up to
    // eight arguments, none, or more.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void KeyMessagesWriteAsDesktopDoes(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("KeyMessagesFixture", $$"""
            using System;
            {{Types}}
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    try { ArgumentOutOfRangeException.ThrowIfNegative(input - 4, "count"); return 1; }
                    catch (ArgumentOutOfRangeException e)
                    {
                        if (e.Message != "ArgumentOutOfRange_Generic_MustBeNonNegative, count, -1 Arg_ParamName_Name, count\nArgumentOutOfRange_ActualValue, -1") return 2;
                    }
                    try { _ = string.Format(input > 100 ? "{0}" : "{x}", input); return 3; }
                    catch (FormatException e)
                    {
                        if (e.Message != "Format_InvalidStringWithOffsetAndReason, 1, Format_ExpectedAsciiDigit") return 4;
                    }
                    try { ArgumentOutOfRangeException.ThrowIfGreaterThan(input + 4L, 2L, null); return 5; }
                    catch (ArgumentOutOfRangeException e)
                    {
                        if (e.Message != "ArgumentOutOfRange_Generic_MustBeLessOrEqual, , 7, 2\nArgumentOutOfRange_ActualValue, 7") return 6;
                    }
                    if (Keys.Join("{k}", input) != "{k}, 3") return 7;
                    if (Keys.Join("k", 'c') != "k, c") return 8;
                    if (Keys.Semicolons("k", input) != "k; 3") return 9;
                    if (Keys.Join("k", (string?)null, input) != "k, , 3") return 10;
                    if (Keys.Join("k", new Plain(), (long)-input) != "k, pl, -3") return 11;
                    if (Keys.Join("k", (object)new Both()) != "k, plain") return 12;
                    if (Keys.Join("k", input + 0.5) != "k, 3.5") return 13;
                    if (Keys.Join("k", (DayOfWeek)input) != "k, Wednesday") return 14;
                    if (Keys.Join("k", (object?)null, (int?)null, (int?)input) != "k, , , 3") return 15;
                    if (Keys.Many("k", (string?)null, input, "s", 'c') != "k, , 3, s, c") return 18;
                    if (Keys.Many("k") != "k, ") return 19;
                    if (Keys.Many("k", input, input + 1L, (object?)null, 2.5, "x") != "k, 3, 4, , 2.5, x") return 20;
                    if (Keys.Many("{k}", new Both(), new Plain(), (DayOfWeek)input, input + 0.5, (object)new Both(), 'c', "s", (int?)input) !=
                        "{k}, plain, pl, Wednesday, 3.5, plain, c, s, 3") return 21;
                    if (Keys.Many("k", 1, 2, 3, 4, 5, 6, 7, 8, input) != "k, 1, 2, 3, 4, 5, 6, 7, 8, 3") return 22;
                    if (Keys.Many("k", input, 'c', "s", 2.5, new Plain()) != "k, 3, c, s, 2.5, pl") return 24;
                    if (Keys.Many("k", input, 'c', "s", 2.5, new Plain(), (long)input) != "k, 3, c, s, 2.5, pl, 3") return 25;
                    if (Keys.Many("k", input, 'c', "s", 2.5, new Plain(), (long)input, (DayOfWeek)input) !=
                        "k, 3, c, s, 2.5, pl, 3, Wednesday") return 26;
                    if (Keys.Elements("k", input, 'c', "s", 2.5) != "k; 3; c; s; 2.5") return 23;
                    try { ArgumentOutOfRangeException.ThrowIfNegative(input - 4.5, "x"); return 16; }
                    catch (ArgumentOutOfRangeException e)
                    {
                        if (e.Message != "ArgumentOutOfRange_Generic_MustBeNonNegative, x, -1.5 Arg_ParamName_Name, x\nArgumentOutOfRange_ActualValue, -1.5") return 17;
                    }
                    return 42;
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization) with
        { FeatureSwitches = ResourceKeys });

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // A call of keys becomes StringCompositeFormat.Format whatever its arguments, a params one for up to eight it
    // builds; a join by another separator, of no arguments or more than eight, or of an array C# leaves an element of
    // unstored (a null literal), stays as it is.
    [Theory]
    [InlineData("Keys.Join(\"k\", input)", true)]
    [InlineData("Keys.Join(\"{k}\", (string?)null, input)", true)]
    [InlineData("Keys.Join(\"k\", 'c')", true)]
    [InlineData("Keys.Join(\"k\", (object)new Both(), input + 0.5, (DayOfWeek)input)", true)]
    [InlineData("Keys.Many(\"k\", input, \"s\", 'c', input + 0.5)", true)]
    [InlineData("Keys.Many(\"k\", (string?)null, input, \"s\", 'c')", false)]
    [InlineData("Keys.Many(\"{k}\", new Both(), new Plain(), (DayOfWeek)input, input + 0.5, (object)new Both(), 'c', \"s\", (int?)input)", true)]
    [InlineData("Keys.Many(\"k\", 1, 2, 3, 4, 5, 6, 7, 8, input)", false)]
    [InlineData("Keys.Many(\"k\")", false)]
    [InlineData("Keys.Semicolons(\"k\", input)", false)]
    [InlineData("Keys.Elements(\"k\", input, 'c', \"s\", 2.5)", false)]
    public void KeyJoinsOfStringHolesBecomeStringFormats(string expression, bool rewritten)
    {
        var calls = RunCalls($"public static int Run(int input) => ({expression}).Length;");

        Assert.Equal(rewritten, calls.Any(static method => method.StartsWith("System.Text.StringCompositeFormat::", StringComparison.Ordinal)));
        Assert.Equal(!rewritten, calls.Any(static method => method.StartsWith("Keys::", StringComparison.Ordinal)));
    }

    // Under keys an argument check that throws writes its message, the value it was given included, without string.Join
    // over objects: no object's ToString() is reached by dispatch, so no exception's ToString() (with its stack trace and
    // type names) either.
    [Fact]
    public void KeyMessagesReachNoObjectToString()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("KeyReachFixture", """
            using System;
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    try { ArgumentOutOfRangeException.ThrowIfNegative(input); return 1; }
                    catch (ArgumentOutOfRangeException e) { return e.Message.Length; }
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32) with
        { FeatureSwitches = ResourceKeys });

        var reached = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}")
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("System.Text.StringCompositeFormat::Format", reached);
        Assert.DoesNotContain("System.String::JoinCore", reached);
        Assert.DoesNotContain("System.Exception::ToString", reached);
    }

    private static readonly ImmutableDictionary<string, bool> ResourceKeys =
        ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", true);

    // Every call in a body of thousands is rewritten, in one pass over it.
    [Fact]
    public void ABodyOfManyFormatsIsRewrittenThroughout()
    {
        var body = new StringBuilder("public static int Run(int input) { var total = 0;");
        for (var index = 0; index < 2_000; index++)
        {
            body.Append(CultureInfo.InvariantCulture, $"total += Messages.Format(\"{index}:{{0}}{{1,3}}\", input + {index}, \"t\").Length;");
        }
        body.Append("return total; }");

        var reached = ReachedMethods(body.ToString());

        Assert.DoesNotContain("System.Text.ValueStringBuilder::AppendFormatHelper", reached);
        Assert.DoesNotContain("Messages::Format", reached);
    }

    // The methods Run calls, compiled at O0.
    private static List<string> RunCalls(string run)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource(
            "ConstantCompositeFormatProbe",
            $$"""
            using System;
            {{Types}}
            public static class EntryPoint
            {
                {{run}}
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32,
            Optimization: FinalWasmOptimization.O0));
        var body = result.Program.Methods.Values.Single(static body =>
            body.Method.DeclaringType.FullName == "EntryPoint" && body.Method.Definition.Name == "Run");
        return
        [
            .. body.Body.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.MethodInstance>()
                .Select(static operand => $"{operand.Value.DeclaringType.FullName}::{operand.Value.Definition.Name}"),
        ];
    }

    private static List<string> ReachedMethods(string run)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource(
            "ConstantCompositeFormatProbe",
            $$"""
            using System;
            {{Types}}
            public static class EntryPoint
            {
                {{run}}
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32));
        return
        [
            .. result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
                .Select(static body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}")
                .Distinct(StringComparer.Ordinal),
        ];
    }

    private static int Execute(string checks, int count, bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var source = $$"""
            using System;
            namespace ConstantCompositeFormatFixture;
            {{Types}}
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    {{checks}}
                    return {{count}};
                }
            }
            """;
        var assembly = optimize
            ? assets.CompileOptimizedSource("ConstantCompositeFormatFixture", source)
            : assets.CompileSource("ConstantCompositeFormatFixture", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "ConstantCompositeFormatFixture.EntryPoint", "Run", [], Target: target));
        return ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd);
    }

    private static string DesktopOutcome(StringBuilder builder, Action<StringBuilder> append)
    {
        try
        {
            append(builder);
            return builder.ToString();
        }
        catch (ArgumentOutOfRangeException)
        {
            return builder + "!range";
        }
        catch (InvalidOperationException)
        {
            return builder + "!op";
        }
    }

    private sealed class Thrower
    {
        public override string ToString() => throw new InvalidOperationException();
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private sealed class IntegerFormatter : IFormatProvider, ICustomFormatter
    {
        public object? GetFormat(Type? formatType) => formatType == typeof(ICustomFormatter) ? this : null;
        public string Format(string? format, object? arg, IFormatProvider? formatProvider) => arg is int i ? "#" + i + format : null!;
    }

    private sealed class Formattable(int value) : IFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider) => "F" + value + ":" + format;
        public override string ToString() => "plain";
    }

    private class Base
    {
        public override string ToString() => "base";
    }

    private sealed class Derived : Base, IFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider) => "derived:" + format;
    }

    private sealed class Plain
    {
        public override string ToString() => "pl";
    }

    private class Chain
    {
        public override string ToString() => "chain";
    }

    private class Middle : Chain
    {
    }

    private sealed class Leaf : Middle, IFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider) => "leaf:" + format;
    }

    private class Root
    {
        public override string ToString() => "root";
    }

    private sealed class Generic<T> : Root, IFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider) => "generic:" + (default(T) is int ? "int:" : "other:") + format;
    }

    private static class Outer
    {
        public class NestedBase
        {
            public override string ToString() => "nested";
        }

        public sealed class Nested : NestedBase, IFormattable
        {
            public string ToString(string? format, IFormatProvider? formatProvider) => "nested:" + format;
        }
    }

    private readonly struct Point(int x)
    {
        public override string ToString() => "P" + x;
    }

    [Flags] private enum Permission : byte { None = 0, Read = 1, Write = 2, Execute = 4, ReadWrite = Read | Write }

    private enum Signed : long { Min = long.MinValue, MinusOne = -1, Zero = 0, Max = long.MaxValue }

    private enum Small : sbyte { Low = -5, High = 7 }

    [Flags] private enum Wide : ulong { LowBit = 1, HighBit = 0x8000000000000000 }

    private enum Ordinary { First, Second, Tenth = 10 }

    private enum Short : ushort { One = 1, Top = ushort.MaxValue }
}
