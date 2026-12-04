// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Guid and Version parse and format in every format, through UTF-16 and UTF-8, with upstream's exception messages,
// and the special floating-point values trimmed of Unicode white space in UTF-8. Every expected value is what desktop
// .NET 11 returns for the same source (it returns 42 there).
public sealed class GuidAndVersionFormattingCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void ParsesAndFormatsAsDesktopDoes(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var result = executor.Execute(new CompilationScenario(
            "GuidVersionUtf8", Source, "GuidVersionUtf8.EntryPoint", optimize, target, 41, []));

        Assert.Equal(42, result);
    }

    private const string Source = """
        using System;
        using System.Buffers;
        using System.Buffers.Text;
        using System.Globalization;
        using System.Text;
        namespace GuidVersionUtf8;
        public static class EntryPoint
        {
            private const string D = "00112233-4455-6677-8899-aabbccddeeff";

            public static int Run(int input)
            {
                var g = Guid.Parse(D);
                if (Guid.Parse("00112233445566778899aabbccddeeff") != g) return 1;
                if (Guid.Parse("{00112233-4455-6677-8899-aabbccddeeff}") != g) return 2;
                if (Guid.Parse("(00112233-4455-6677-8899-aabbccddeeff)") != g) return 3;
                if (Guid.Parse("{0x00112233,0x4455,0x6677,{0x88,0x99,0xaa,0xbb,0xcc,0xdd,0xee,0xff}}") != g) return 4;
                if (Guid.Parse("   " + D + "  ") != g) return 5;
                if (Guid.Parse("00112233-4455-6677-8899-AABBCCDDEEFF") != g) return 6;
                if (Guid.ParseExact("00112233445566778899aabbccddeeff", "N") != g) return 7;
                if (Guid.TryParseExact(D, "N", out _)) return 8;
                if (Guid.TryParse("00112233-4455-6677-8899-aabbccddeefg", out _)) return 9;
                if (Guid.TryParse("", out _)) return 10;
                if (g.ToString("N") != "00112233445566778899aabbccddeeff") return 11;
                if (g.ToString("B") != "{00112233-4455-6677-8899-aabbccddeeff}") return 12;
                if (g.ToString("P") != "(00112233-4455-6677-8899-aabbccddeeff)") return 13;
                if (g.ToString("X") != "{0x00112233,0x4455,0x6677,{0x88,0x99,0xaa,0xbb,0xcc,0xdd,0xee,0xff}}") return 14;
                if (g.ToString("D") != D || g.ToString() != D || g.ToString(null, CultureInfo.InvariantCulture) != D) return 15;

                Span<char> chars = stackalloc char[68];
                if (!g.TryFormat(chars, out var written, "B") || written != 38 || !chars[..written].SequenceEqual("{00112233-4455-6677-8899-aabbccddeeff}")) return 16;
                if (g.TryFormat(chars[..35], out written)) return 17;
                Span<byte> bytes = stackalloc byte[68];
                if (!g.TryFormat(bytes, out written, "X") || written != 68 || Encoding.UTF8.GetString(bytes[..written]) != g.ToString("X")) return 18;
                if (!g.TryFormat(bytes, out written, "N") || written != 32 || !bytes[..written].SequenceEqual("00112233445566778899aabbccddeeff"u8)) return 19;
                if (Guid.Parse(" {00112233-4455-6677-8899-aabbccddeeff} "u8) != g) return 20;
                if (Guid.TryParse("00112233-4455-6677-8899-aabbccddeeff-"u8, out _)) return 21;

                if (!Utf8Formatter.TryFormat(g, bytes, out written, new StandardFormat('P')) || written != 38 || bytes[0] != (byte)'(') return 22;
                if (!Utf8Parser.TryParse("00112233445566778899aabbccddeeffZZ"u8, out Guid parsed, out var consumed, 'N') || parsed != g || consumed != 32) return 23;

                var h = Guid.Parse("00112233-4455-6677-8899-aabbccddeef0");
                if (g == h || !(g != h) || g.Equals(h) || !g.Equals(Guid.Parse(D)) || g.CompareTo(h) <= 0 || h.CompareTo(g) >= 0 || g.CompareTo((object?)null) != 1) return 24;
                if (!(h < g) || g < h || !(g >= h)) return 25;
                if (g.GetHashCode() != (0x00112233 ^ unchecked((int)0x66774455) ^ unchecked((int)0xbbaa9988) ^ unchecked((int)0xffeeddcc))) return 26;
                try { g.CompareTo("x"); return 27; } catch (ArgumentException e) when (e.Message.StartsWith("Object must be of type GUID.")) { }
                try { Guid.Parse("not a guid"); return 28; } catch (FormatException e) when (e.Message == "Unrecognized Guid format.") { }
                try { Guid.Parse("00112233-4455-6677-8899-aabbccddeefg"); return 29; } catch (FormatException e) when (e.Message == "Guid string should only contain hexadecimal characters.") { }
                try { g.ToString("Q"); return 30; } catch (FormatException e) when (e.Message.StartsWith("Format string can be only")) { }
                try { _ = new Guid(new byte[15]); return 31; } catch (ArgumentException e) when (e.Message.StartsWith("Byte array for Guid must be exactly 16 bytes long.")) { }

                var v = Version.Parse("10.2.30.4");
                if (v.Major != 10 || v.Minor != 2 || v.Build != 30 || v.Revision != 4) return 40;
                if (v.ToString(2) != "10.2" || v.ToString() != "10.2.30.4") return 41;
                if (Version.Parse("1.2"u8) != new Version(1, 2)) return 42;
                if (Version.TryParse("1.2.3.4.5", out _) || Version.TryParse("1", out _) || Version.TryParse("1.-2", out _)) return 43;
                if (!Version.TryParse(" 1.2", out var spaced) || spaced != new Version(1, 2)) return 44;
                if (!v.TryFormat(bytes, 3, out written) || !bytes[..written].SequenceEqual("10.2.30"u8)) return 45;
                if (v.TryFormat(chars[..8], out written)) return 46;
                if (!v.TryFormat(chars, out written) || !chars[..written].SequenceEqual("10.2.30.4")) return 47;
                if (new Version(1, 2).CompareTo(new Version(1, 2, 0)) >= 0 || new Version(1, 2, 3).Build != 3 || new Version(1, 2).Build != -1) return 48;
                if (new Version(2, 0x00010002).MajorRevision != -1 || new Version(1, 2, 3, 0x00050006).MajorRevision != 5 || new Version(1, 2, 3, 0x00050006).MinorRevision != 6) return 49;
                try { Version.Parse("1"); return 50; } catch (ArgumentException e) when (e.Message.StartsWith("Version string portion was too short or too long.")) { }
                try { Version.Parse("1.x"); return 51; } catch (FormatException e) when (e.Message == "The input string '1.x' was not in a correct format.") { }
                try { v.CompareTo("x"); return 52; } catch (ArgumentException e) when (e.Message.StartsWith("Object must be of type Version.")) { }
                try { v.ToString(5); return 53; } catch (ArgumentException) { }

                // Number styles allow only ASCII white space around digits, but the special values ("Infinity", "NaN") trim
                // Unicode white space (Number.SpanTrimStart, MemoryExtensions.TrimStartUtf8 for UTF-8).
                if (double.TryParse("\u00A0\u2003 1.5 \u00A0"u8, CultureInfo.InvariantCulture, out _)) return 60;
                if (double.Parse(" \t1.5 \r\n"u8, CultureInfo.InvariantCulture) != 1.5) return 61;
                if (!double.IsPositiveInfinity(double.Parse("\u2003Infinity\u00A0"u8, CultureInfo.InvariantCulture))) return 62;
                if (!double.IsNaN(float.Parse(" \u00A0NaN"u8, CultureInfo.InvariantCulture))) return 63;
                if (!double.IsNaN(double.Parse("NaN\u2003"u8, CultureInfo.InvariantCulture))) return 64;
                if (double.TryParse("-\u00A0Infinity"u8, CultureInfo.InvariantCulture, out _)) return 65;
                if (double.TryParse("1.5\u00A0x"u8, CultureInfo.InvariantCulture, out _)) return 66;
                if (!double.IsNegativeInfinity(double.Parse(" -Infinity\t"u8, CultureInfo.InvariantCulture))) return 67;
                if (double.TryParse("+ NaN"u8, CultureInfo.InvariantCulture, out _)) return 68;
                return 42;
            }
        }
        """;
}
