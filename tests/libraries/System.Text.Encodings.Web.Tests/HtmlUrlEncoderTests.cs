// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#if COVERAGE
extern alias coverage;
using HtmlEncoder = coverage::System.Text.Encodings.Web.HtmlEncoder;
using JavaScriptEncoder = coverage::System.Text.Encodings.Web.JavaScriptEncoder;
using TextEncoder = coverage::System.Text.Encodings.Web.TextEncoder;
using TextEncoderSettings = coverage::System.Text.Encodings.Web.TextEncoderSettings;
using UnicodeRange = coverage::System.Text.Unicode.UnicodeRange;
using UnicodeRanges = coverage::System.Text.Unicode.UnicodeRanges;
using UrlEncoder = coverage::System.Text.Encodings.Web.UrlEncoder;
#else
using System.Text.Encodings.Web;
using System.Text.Unicode;
#endif
using System;
using System.Buffers;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.Encodings.Web.Tests;

// HtmlEncoder, UrlEncoder and UnicodeRanges. Every expected value is desktop .NET 11's output, which the desktop lane
// checks against .NET's own System.Text.Encodings.Web.
public sealed class HtmlUrlEncoderTests
{
    [Test]
    public async Task DefaultHtmlEncoderEscapesMarkupAndNonAscii()
    {
        await Assert.That(HtmlEncoder.Default.Encode("A<>&\"'`+é😀\n"))
            .IsEqualTo("A&lt;&gt;&amp;&quot;&#x27;`&#x2B;&#xE9;&#x1F600;&#xA;");
        await Assert.That(HtmlEncoder.Default.Encode("plain text")).IsEqualTo("plain text");
        await Assert.That(HtmlEncoder.Default.WillEncode('<')).IsTrue();
        await Assert.That(HtmlEncoder.Default.WillEncode('a')).IsFalse();
        await Assert.That(HtmlEncoder.Default.WillEncode(0x00E9)).IsTrue();
        await Assert.That(HtmlEncoder.Default.MaxOutputCharactersPerInputCharacter).IsEqualTo(8);
        await Assert.That(HtmlEncoder.Default.FindFirstCharacterToEncodeUtf8(Encoding.UTF8.GetBytes("abc<"))).IsEqualTo(3);
        await Assert.That(FindFirstCharacterToEncode(HtmlEncoder.Default, "abc&d")).IsEqualTo(3);
        await Assert.That(ReferenceEquals(HtmlEncoder.Default, HtmlEncoder.Default)).IsTrue();
    }

    [Test]
    public async Task HtmlEncoderHonorsRangesWritersAndUtf8()
    {
        var latin = HtmlEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Latin1Supplement);
        await Assert.That(latin.Encode("é<😀")).IsEqualTo("é&lt;&#x1F600;");
        await Assert.That(latin.WillEncode(0x00E9)).IsFalse();

        var settings = new TextEncoderSettings(UnicodeRanges.BasicLatin);
        settings.AllowCharacter('é');
        await Assert.That(HtmlEncoder.Create(settings).Encode("éè")).IsEqualTo("é&#xE8;");

        var writer = new StringWriter();
        HtmlEncoder.Default.Encode(writer, "x<y", 1, 1);
        await Assert.That(writer.ToString()).IsEqualTo("&lt;");

        var destination = new byte[64];
        var status = HtmlEncoder.Default.EncodeUtf8(Encoding.UTF8.GetBytes("<é>"), destination, out var consumed, out var written);
        await Assert.That(status).IsEqualTo(OperationStatus.Done);
        await Assert.That(consumed).IsEqualTo(4);
        await Assert.That(Encoding.UTF8.GetString(destination, 0, written)).IsEqualTo("&lt;&#xE9;&gt;");
    }

    [Test]
    public async Task HtmlEncoderFactoriesRejectNullArguments()
    {
        await Assert.That(ThrowsArgumentNull(() => HtmlEncoder.Create((TextEncoderSettings)null!))).IsTrue();
        await Assert.That(ThrowsArgumentNull(() => HtmlEncoder.Create((UnicodeRange[])null!))).IsTrue();
    }

    // Each escape form, written whole into a buffer of its exact length and refused by a buffer one shorter: the
    // named entities, and the hexadecimal form at each of its lengths (&#xA; to &#x10FFFF;).
    [Test]
    public async Task HtmlEscapesStopWhenTheDestinationIsFull()
    {
        (string Input, string Escaped)[] cases =
        [
            ("<", "&lt;"),
            (">", "&gt;"),
            ("&", "&amp;"),
            ("\"", "&quot;"),
            ("\n", "&#xA;"),
            ("é", "&#xE9;"),
            ("\u0100", "&#x100;"),
            ("\uFFFD", "&#xFFFD;"),
            ("😀", "&#x1F600;"),
            ("\U0010FFFD", "&#x10FFFD;"),
        ];

        foreach (var (input, escaped) in cases)
        {
            await AssertEscapeStopsWhenFull(HtmlEncoder.Default, input, escaped);
        }
    }

    [Test]
    public async Task DefaultUrlEncoderPercentEncodesUtf8()
    {
        await Assert.That(UrlEncoder.Default.Encode("a b&c/d?e=f#g+é😀"))
            .IsEqualTo("a%20b%26c%2Fd%3Fe%3Df%23g%2B%C3%A9%F0%9F%98%80");
        await Assert.That(UrlEncoder.Default.Encode("unreserved-._~")).IsEqualTo("unreserved-._~");
        await Assert.That(UrlEncoder.Default.WillEncode(' ')).IsTrue();
        await Assert.That(UrlEncoder.Default.WillEncode('-')).IsFalse();
        await Assert.That(UrlEncoder.Default.WillEncode('~')).IsFalse();
        await Assert.That(UrlEncoder.Default.MaxOutputCharactersPerInputCharacter).IsEqualTo(9);
        await Assert.That(UrlEncoder.Default.FindFirstCharacterToEncodeUtf8(Encoding.UTF8.GetBytes("ab/"))).IsEqualTo(2);
        await Assert.That(FindFirstCharacterToEncode(UrlEncoder.Default, "a?b")).IsEqualTo(1);
        await Assert.That(UrlEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Latin1Supplement).Encode("é ü"))
            .IsEqualTo("é%20ü");
        await Assert.That(ReferenceEquals(UrlEncoder.Default, UrlEncoder.Default)).IsTrue();

        var settings = new TextEncoderSettings(UnicodeRanges.BasicLatin);
        settings.AllowCharacter('ü');
        await Assert.That(UrlEncoder.Create(settings).Encode("üé")).IsEqualTo("ü%C3%A9");

        var writer = new StringWriter();
        UrlEncoder.Default.Encode(writer, "x y", 1, 1);
        await Assert.That(writer.ToString()).IsEqualTo("%20");

        var destination = new byte[64];
        var status = UrlEncoder.Default.EncodeUtf8(Encoding.UTF8.GetBytes("a é"), destination, out var consumed, out var written);
        await Assert.That(status).IsEqualTo(OperationStatus.Done);
        await Assert.That(consumed).IsEqualTo(4);
        await Assert.That(Encoding.UTF8.GetString(destination, 0, written)).IsEqualTo("a%20%C3%A9");
    }

    // The URL encoder escapes these even when the settings allow them: the characters URLs reserve, and U+FFF0..U+FFFF.
    [Test]
    public async Task UrlEncoderEscapesReservedCharactersThatTheSettingsAllow()
    {
        var encoder = UrlEncoder.Create(UnicodeRanges.All);
        const string reserved = " #%/:=?[\\]^`{|}\uFFF0\uFFFF";

        await Assert.That(encoder.Encode(reserved))
            .IsEqualTo("%20%23%25%2F%3A%3D%3F%5B%5C%5D%5E%60%7B%7C%7D%EF%BF%B0%EF%BF%BF");
        foreach (var character in reserved)
        {
            await Assert.That(encoder.WillEncode(character)).IsTrue();
        }

        await Assert.That(encoder.WillEncode('a')).IsFalse();
        await Assert.That(encoder.Encode("éж中")).IsEqualTo("éж中");
    }

    [Test]
    public async Task UrlEncoderFactoriesRejectNullArguments()
    {
        await Assert.That(ThrowsArgumentNull(() => UrlEncoder.Create((TextEncoderSettings)null!))).IsTrue();
        await Assert.That(ThrowsArgumentNull(() => UrlEncoder.Create((UnicodeRange[])null!))).IsTrue();
    }

    // Each UTF-8 length, percent-encoded whole into a buffer of its exact length and refused by a buffer one shorter.
    [Test]
    public async Task UrlEscapesStopWhenTheDestinationIsFull()
    {
        (string Input, string Escaped)[] cases =
        [
            (" ", "%20"),
            ("é", "%C3%A9"),
            ("€", "%E2%82%AC"),
            ("😀", "%F0%9F%98%80"),
        ];

        foreach (var (input, escaped) in cases)
        {
            await AssertEscapeStopsWhenFull(UrlEncoder.Default, input, escaped);
        }
    }

    // Every member of UnicodeRanges, against the block desktop .NET 11 reports for it; each read returns one instance.
    [Test]
    public async Task EveryNamedUnicodeRangeMatchesItsBlock()
    {
        (UnicodeRange Range, string Name, int First, int Length)[] ranges =
        [
            (UnicodeRanges.All, "All", 0x0000, 0x10000),
            (UnicodeRanges.BasicLatin, "BasicLatin", 0x0000, 0x80),
            (UnicodeRanges.None, "None", 0x0000, 0x0),
            (UnicodeRanges.Latin1Supplement, "Latin1Supplement", 0x0080, 0x80),
            (UnicodeRanges.LatinExtendedA, "LatinExtendedA", 0x0100, 0x80),
            (UnicodeRanges.LatinExtendedB, "LatinExtendedB", 0x0180, 0xD0),
            (UnicodeRanges.IpaExtensions, "IpaExtensions", 0x0250, 0x60),
            (UnicodeRanges.SpacingModifierLetters, "SpacingModifierLetters", 0x02B0, 0x50),
            (UnicodeRanges.CombiningDiacriticalMarks, "CombiningDiacriticalMarks", 0x0300, 0x70),
            (UnicodeRanges.GreekandCoptic, "GreekandCoptic", 0x0370, 0x90),
            (UnicodeRanges.Cyrillic, "Cyrillic", 0x0400, 0x100),
            (UnicodeRanges.CyrillicSupplement, "CyrillicSupplement", 0x0500, 0x30),
            (UnicodeRanges.Armenian, "Armenian", 0x0530, 0x60),
            (UnicodeRanges.Hebrew, "Hebrew", 0x0590, 0x70),
            (UnicodeRanges.Arabic, "Arabic", 0x0600, 0x100),
            (UnicodeRanges.Syriac, "Syriac", 0x0700, 0x50),
            (UnicodeRanges.ArabicSupplement, "ArabicSupplement", 0x0750, 0x30),
            (UnicodeRanges.Thaana, "Thaana", 0x0780, 0x40),
            (UnicodeRanges.NKo, "NKo", 0x07C0, 0x40),
            (UnicodeRanges.Samaritan, "Samaritan", 0x0800, 0x40),
            (UnicodeRanges.Mandaic, "Mandaic", 0x0840, 0x20),
            (UnicodeRanges.SyriacSupplement, "SyriacSupplement", 0x0860, 0x10),
            (UnicodeRanges.ArabicExtendedB, "ArabicExtendedB", 0x0870, 0x30),
            (UnicodeRanges.ArabicExtendedA, "ArabicExtendedA", 0x08A0, 0x60),
            (UnicodeRanges.Devanagari, "Devanagari", 0x0900, 0x80),
            (UnicodeRanges.Bengali, "Bengali", 0x0980, 0x80),
            (UnicodeRanges.Gurmukhi, "Gurmukhi", 0x0A00, 0x80),
            (UnicodeRanges.Gujarati, "Gujarati", 0x0A80, 0x80),
            (UnicodeRanges.Oriya, "Oriya", 0x0B00, 0x80),
            (UnicodeRanges.Tamil, "Tamil", 0x0B80, 0x80),
            (UnicodeRanges.Telugu, "Telugu", 0x0C00, 0x80),
            (UnicodeRanges.Kannada, "Kannada", 0x0C80, 0x80),
            (UnicodeRanges.Malayalam, "Malayalam", 0x0D00, 0x80),
            (UnicodeRanges.Sinhala, "Sinhala", 0x0D80, 0x80),
            (UnicodeRanges.Thai, "Thai", 0x0E00, 0x80),
            (UnicodeRanges.Lao, "Lao", 0x0E80, 0x80),
            (UnicodeRanges.Tibetan, "Tibetan", 0x0F00, 0x100),
            (UnicodeRanges.Myanmar, "Myanmar", 0x1000, 0xA0),
            (UnicodeRanges.Georgian, "Georgian", 0x10A0, 0x60),
            (UnicodeRanges.HangulJamo, "HangulJamo", 0x1100, 0x100),
            (UnicodeRanges.Ethiopic, "Ethiopic", 0x1200, 0x180),
            (UnicodeRanges.EthiopicSupplement, "EthiopicSupplement", 0x1380, 0x20),
            (UnicodeRanges.Cherokee, "Cherokee", 0x13A0, 0x60),
            (UnicodeRanges.UnifiedCanadianAboriginalSyllabics, "UnifiedCanadianAboriginalSyllabics", 0x1400, 0x280),
            (UnicodeRanges.Ogham, "Ogham", 0x1680, 0x20),
            (UnicodeRanges.Runic, "Runic", 0x16A0, 0x60),
            (UnicodeRanges.Tagalog, "Tagalog", 0x1700, 0x20),
            (UnicodeRanges.Hanunoo, "Hanunoo", 0x1720, 0x20),
            (UnicodeRanges.Buhid, "Buhid", 0x1740, 0x20),
            (UnicodeRanges.Tagbanwa, "Tagbanwa", 0x1760, 0x20),
            (UnicodeRanges.Khmer, "Khmer", 0x1780, 0x80),
            (UnicodeRanges.Mongolian, "Mongolian", 0x1800, 0xB0),
            (UnicodeRanges.UnifiedCanadianAboriginalSyllabicsExtended, "UnifiedCanadianAboriginalSyllabicsExtended", 0x18B0, 0x50),
            (UnicodeRanges.Limbu, "Limbu", 0x1900, 0x50),
            (UnicodeRanges.TaiLe, "TaiLe", 0x1950, 0x30),
            (UnicodeRanges.NewTaiLue, "NewTaiLue", 0x1980, 0x60),
            (UnicodeRanges.KhmerSymbols, "KhmerSymbols", 0x19E0, 0x20),
            (UnicodeRanges.Buginese, "Buginese", 0x1A00, 0x20),
            (UnicodeRanges.TaiTham, "TaiTham", 0x1A20, 0x90),
            (UnicodeRanges.CombiningDiacriticalMarksExtended, "CombiningDiacriticalMarksExtended", 0x1AB0, 0x50),
            (UnicodeRanges.Balinese, "Balinese", 0x1B00, 0x80),
            (UnicodeRanges.Sundanese, "Sundanese", 0x1B80, 0x40),
            (UnicodeRanges.Batak, "Batak", 0x1BC0, 0x40),
            (UnicodeRanges.Lepcha, "Lepcha", 0x1C00, 0x50),
            (UnicodeRanges.OlChiki, "OlChiki", 0x1C50, 0x30),
            (UnicodeRanges.CyrillicExtendedC, "CyrillicExtendedC", 0x1C80, 0x10),
            (UnicodeRanges.GeorgianExtended, "GeorgianExtended", 0x1C90, 0x30),
            (UnicodeRanges.SundaneseSupplement, "SundaneseSupplement", 0x1CC0, 0x10),
            (UnicodeRanges.VedicExtensions, "VedicExtensions", 0x1CD0, 0x30),
            (UnicodeRanges.PhoneticExtensions, "PhoneticExtensions", 0x1D00, 0x80),
            (UnicodeRanges.PhoneticExtensionsSupplement, "PhoneticExtensionsSupplement", 0x1D80, 0x40),
            (UnicodeRanges.CombiningDiacriticalMarksSupplement, "CombiningDiacriticalMarksSupplement", 0x1DC0, 0x40),
            (UnicodeRanges.LatinExtendedAdditional, "LatinExtendedAdditional", 0x1E00, 0x100),
            (UnicodeRanges.GreekExtended, "GreekExtended", 0x1F00, 0x100),
            (UnicodeRanges.GeneralPunctuation, "GeneralPunctuation", 0x2000, 0x70),
            (UnicodeRanges.SuperscriptsandSubscripts, "SuperscriptsandSubscripts", 0x2070, 0x30),
            (UnicodeRanges.CurrencySymbols, "CurrencySymbols", 0x20A0, 0x30),
            (UnicodeRanges.CombiningDiacriticalMarksforSymbols, "CombiningDiacriticalMarksforSymbols", 0x20D0, 0x30),
            (UnicodeRanges.LetterlikeSymbols, "LetterlikeSymbols", 0x2100, 0x50),
            (UnicodeRanges.NumberForms, "NumberForms", 0x2150, 0x40),
            (UnicodeRanges.Arrows, "Arrows", 0x2190, 0x70),
            (UnicodeRanges.MathematicalOperators, "MathematicalOperators", 0x2200, 0x100),
            (UnicodeRanges.MiscellaneousTechnical, "MiscellaneousTechnical", 0x2300, 0x100),
            (UnicodeRanges.ControlPictures, "ControlPictures", 0x2400, 0x40),
            (UnicodeRanges.OpticalCharacterRecognition, "OpticalCharacterRecognition", 0x2440, 0x20),
            (UnicodeRanges.EnclosedAlphanumerics, "EnclosedAlphanumerics", 0x2460, 0xA0),
            (UnicodeRanges.BoxDrawing, "BoxDrawing", 0x2500, 0x80),
            (UnicodeRanges.BlockElements, "BlockElements", 0x2580, 0x20),
            (UnicodeRanges.GeometricShapes, "GeometricShapes", 0x25A0, 0x60),
            (UnicodeRanges.MiscellaneousSymbols, "MiscellaneousSymbols", 0x2600, 0x100),
            (UnicodeRanges.Dingbats, "Dingbats", 0x2700, 0xC0),
            (UnicodeRanges.MiscellaneousMathematicalSymbolsA, "MiscellaneousMathematicalSymbolsA", 0x27C0, 0x30),
            (UnicodeRanges.SupplementalArrowsA, "SupplementalArrowsA", 0x27F0, 0x10),
            (UnicodeRanges.BraillePatterns, "BraillePatterns", 0x2800, 0x100),
            (UnicodeRanges.SupplementalArrowsB, "SupplementalArrowsB", 0x2900, 0x80),
            (UnicodeRanges.MiscellaneousMathematicalSymbolsB, "MiscellaneousMathematicalSymbolsB", 0x2980, 0x80),
            (UnicodeRanges.SupplementalMathematicalOperators, "SupplementalMathematicalOperators", 0x2A00, 0x100),
            (UnicodeRanges.MiscellaneousSymbolsandArrows, "MiscellaneousSymbolsandArrows", 0x2B00, 0x100),
            (UnicodeRanges.Glagolitic, "Glagolitic", 0x2C00, 0x60),
            (UnicodeRanges.LatinExtendedC, "LatinExtendedC", 0x2C60, 0x20),
            (UnicodeRanges.Coptic, "Coptic", 0x2C80, 0x80),
            (UnicodeRanges.GeorgianSupplement, "GeorgianSupplement", 0x2D00, 0x30),
            (UnicodeRanges.Tifinagh, "Tifinagh", 0x2D30, 0x50),
            (UnicodeRanges.EthiopicExtended, "EthiopicExtended", 0x2D80, 0x60),
            (UnicodeRanges.CyrillicExtendedA, "CyrillicExtendedA", 0x2DE0, 0x20),
            (UnicodeRanges.SupplementalPunctuation, "SupplementalPunctuation", 0x2E00, 0x80),
            (UnicodeRanges.CjkRadicalsSupplement, "CjkRadicalsSupplement", 0x2E80, 0x80),
            (UnicodeRanges.KangxiRadicals, "KangxiRadicals", 0x2F00, 0xE0),
            (UnicodeRanges.IdeographicDescriptionCharacters, "IdeographicDescriptionCharacters", 0x2FF0, 0x10),
            (UnicodeRanges.CjkSymbolsandPunctuation, "CjkSymbolsandPunctuation", 0x3000, 0x40),
            (UnicodeRanges.Hiragana, "Hiragana", 0x3040, 0x60),
            (UnicodeRanges.Katakana, "Katakana", 0x30A0, 0x60),
            (UnicodeRanges.Bopomofo, "Bopomofo", 0x3100, 0x30),
            (UnicodeRanges.HangulCompatibilityJamo, "HangulCompatibilityJamo", 0x3130, 0x60),
            (UnicodeRanges.Kanbun, "Kanbun", 0x3190, 0x10),
            (UnicodeRanges.BopomofoExtended, "BopomofoExtended", 0x31A0, 0x20),
            (UnicodeRanges.CjkStrokes, "CjkStrokes", 0x31C0, 0x30),
            (UnicodeRanges.KatakanaPhoneticExtensions, "KatakanaPhoneticExtensions", 0x31F0, 0x10),
            (UnicodeRanges.EnclosedCjkLettersandMonths, "EnclosedCjkLettersandMonths", 0x3200, 0x100),
            (UnicodeRanges.CjkCompatibility, "CjkCompatibility", 0x3300, 0x100),
            (UnicodeRanges.CjkUnifiedIdeographsExtensionA, "CjkUnifiedIdeographsExtensionA", 0x3400, 0x19C0),
            (UnicodeRanges.YijingHexagramSymbols, "YijingHexagramSymbols", 0x4DC0, 0x40),
            (UnicodeRanges.CjkUnifiedIdeographs, "CjkUnifiedIdeographs", 0x4E00, 0x5200),
            (UnicodeRanges.YiSyllables, "YiSyllables", 0xA000, 0x490),
            (UnicodeRanges.YiRadicals, "YiRadicals", 0xA490, 0x40),
            (UnicodeRanges.Lisu, "Lisu", 0xA4D0, 0x30),
            (UnicodeRanges.Vai, "Vai", 0xA500, 0x140),
            (UnicodeRanges.CyrillicExtendedB, "CyrillicExtendedB", 0xA640, 0x60),
            (UnicodeRanges.Bamum, "Bamum", 0xA6A0, 0x60),
            (UnicodeRanges.ModifierToneLetters, "ModifierToneLetters", 0xA700, 0x20),
            (UnicodeRanges.LatinExtendedD, "LatinExtendedD", 0xA720, 0xE0),
            (UnicodeRanges.SylotiNagri, "SylotiNagri", 0xA800, 0x30),
            (UnicodeRanges.CommonIndicNumberForms, "CommonIndicNumberForms", 0xA830, 0x10),
            (UnicodeRanges.Phagspa, "Phagspa", 0xA840, 0x40),
            (UnicodeRanges.Saurashtra, "Saurashtra", 0xA880, 0x60),
            (UnicodeRanges.DevanagariExtended, "DevanagariExtended", 0xA8E0, 0x20),
            (UnicodeRanges.KayahLi, "KayahLi", 0xA900, 0x30),
            (UnicodeRanges.Rejang, "Rejang", 0xA930, 0x30),
            (UnicodeRanges.HangulJamoExtendedA, "HangulJamoExtendedA", 0xA960, 0x20),
            (UnicodeRanges.Javanese, "Javanese", 0xA980, 0x60),
            (UnicodeRanges.MyanmarExtendedB, "MyanmarExtendedB", 0xA9E0, 0x20),
            (UnicodeRanges.Cham, "Cham", 0xAA00, 0x60),
            (UnicodeRanges.MyanmarExtendedA, "MyanmarExtendedA", 0xAA60, 0x20),
            (UnicodeRanges.TaiViet, "TaiViet", 0xAA80, 0x60),
            (UnicodeRanges.MeeteiMayekExtensions, "MeeteiMayekExtensions", 0xAAE0, 0x20),
            (UnicodeRanges.EthiopicExtendedA, "EthiopicExtendedA", 0xAB00, 0x30),
            (UnicodeRanges.LatinExtendedE, "LatinExtendedE", 0xAB30, 0x40),
            (UnicodeRanges.CherokeeSupplement, "CherokeeSupplement", 0xAB70, 0x50),
            (UnicodeRanges.MeeteiMayek, "MeeteiMayek", 0xABC0, 0x40),
            (UnicodeRanges.HangulSyllables, "HangulSyllables", 0xAC00, 0x2BB0),
            (UnicodeRanges.HangulJamoExtendedB, "HangulJamoExtendedB", 0xD7B0, 0x50),
            (UnicodeRanges.CjkCompatibilityIdeographs, "CjkCompatibilityIdeographs", 0xF900, 0x200),
            (UnicodeRanges.AlphabeticPresentationForms, "AlphabeticPresentationForms", 0xFB00, 0x50),
            (UnicodeRanges.ArabicPresentationFormsA, "ArabicPresentationFormsA", 0xFB50, 0x2B0),
            (UnicodeRanges.VariationSelectors, "VariationSelectors", 0xFE00, 0x10),
            (UnicodeRanges.VerticalForms, "VerticalForms", 0xFE10, 0x10),
            (UnicodeRanges.CombiningHalfMarks, "CombiningHalfMarks", 0xFE20, 0x10),
            (UnicodeRanges.CjkCompatibilityForms, "CjkCompatibilityForms", 0xFE30, 0x20),
            (UnicodeRanges.SmallFormVariants, "SmallFormVariants", 0xFE50, 0x20),
            (UnicodeRanges.ArabicPresentationFormsB, "ArabicPresentationFormsB", 0xFE70, 0x90),
            (UnicodeRanges.HalfwidthandFullwidthForms, "HalfwidthandFullwidthForms", 0xFF00, 0xF0),
            (UnicodeRanges.Specials, "Specials", 0xFFF0, 0x10),
        ];

        await Assert.That(ranges.Length).IsEqualTo(162);
        foreach (var (range, name, first, length) in ranges)
        {
            await Assert.That(range.FirstCodePoint).IsEqualTo(first).Because(name);
            await Assert.That(range.Length).IsEqualTo(length).Because(name);
        }

        await Assert.That(ReferenceEquals(UnicodeRanges.Cyrillic, UnicodeRanges.Cyrillic)).IsTrue();
        await Assert.That(ReferenceEquals(UnicodeRanges.None, UnicodeRanges.None)).IsTrue();
        await Assert.That(ReferenceEquals(UnicodeRanges.All, UnicodeRanges.All)).IsTrue();
    }

    // The JavaScript escapes the same way: the two-char form, \uXXXX, and a surrogate pair as \uXXXX\uXXXX.
    [Test]
    public async Task JavaScriptEscapesStopWhenTheDestinationIsFull()
    {
        (string Input, string Escaped)[] cases =
        [
            ("\n", "\\n"),
            ("é", "\\u00E9"),
            ("😀", "\\uD83D\\uDE00"),
            ("\U0010FFFD", "\\uDBFF\\uDFFD"),
        ];

        foreach (var (input, escaped) in cases)
        {
            await AssertEscapeStopsWhenFull(JavaScriptEncoder.Default, input, escaped);
        }
    }

    // Every hexadecimal digit, in each escape form that writes them: \uXXXX in UTF-16 and UTF-8, and &#xXXXX;.
    [Test]
    public async Task EscapesWriteEveryHexadecimalDigit()
    {
        const string input = "ģ䕧覫췯";
        const string javaScript = "\\u0123\\u4567\\u89AB\\uCDEF";

        await Assert.That(JavaScriptEncoder.Default.Encode(input)).IsEqualTo(javaScript);
        await Assert.That(HtmlEncoder.Default.Encode(input)).IsEqualTo("&#x123;&#x4567;&#x89AB;&#xCDEF;");
        await Assert.That(UrlEncoder.Default.Encode(input)).IsEqualTo("%C4%A3%E4%95%A7%E8%A6%AB%EC%B7%AF");

        var destination = new byte[64];
        await Assert.That(JavaScriptEncoder.Default.EncodeUtf8(Encoding.UTF8.GetBytes(input), destination, out _, out var written))
            .IsEqualTo(OperationStatus.Done);
        await Assert.That(Encoding.UTF8.GetString(destination, 0, written)).IsEqualTo(javaScript);
    }

    // Every byte value as the low and as the high byte of a \uXXXX escape, in UTF-16 and UTF-8. Every char used is one
    // the default encoder escapes: U+70xx are CJK ideographs, and U+xx41 for xx >= 0x01 skips the surrogates.
    [Test]
    public async Task JavaScriptEscapesWriteEveryByteValue()
    {
        var destination = new byte[16];
        for (var value = 0; value <= 0xFF; value++)
        {
            var chars = new[] { (char)(0x7000 | value), (char)((value << 8) | 0x41) };
            foreach (var character in chars)
            {
                if (character < 0x100 || char.IsSurrogate(character))
                {
                    continue;
                }

                var expected = $"\\u{(int)character:X4}";
                var input = character.ToString();
                await Assert.That(JavaScriptEncoder.Default.Encode(input)).IsEqualTo(expected);
                await Assert.That(JavaScriptEncoder.Default.EncodeUtf8(Encoding.UTF8.GetBytes(input), destination, out _, out var written))
                    .IsEqualTo(OperationStatus.Done);
                await Assert.That(Encoding.UTF8.GetString(destination, 0, written)).IsEqualTo(expected);
            }
        }
    }

    // Surrogates through the encoder's loop: a pair is one scalar value, a lone surrogate becomes U+FFFD, and a high
    // surrogate at the end of a block that isn't final waits for more data.
    [Test]
    public async Task HtmlEncoderDecodesSurrogates()
    {
        await Assert.That(HtmlEncoder.Default.Encode("<\uD800x\uDC00😀\uD83D"))
            .IsEqualTo("&lt;&#xFFFD;x&#xFFFD;&#x1F600;&#xFFFD;");

        var destination = new char[16];
        await Assert.That(HtmlEncoder.Default.Encode("<\uD83D".AsSpan(), destination, out var consumed, out var written, isFinalBlock: false))
            .IsEqualTo(OperationStatus.NeedMoreData);
        await Assert.That(consumed).IsEqualTo(1);
        await Assert.That(new string(destination, 0, written)).IsEqualTo("&lt;");
    }

    // A non-ASCII character the settings allow is copied as it is, and only when the destination has room for it.
    [Test]
    public async Task AllowedNonAsciiCharactersNeedRoomInTheDestination()
    {
        var encoder = HtmlEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Latin1Supplement);

        // The escaped '<' comes first, so 'é' goes through the encoder's loop rather than the leading copy.
        var destination = new char[5];
        await Assert.That(encoder.Encode("<é".AsSpan(), destination, out var consumed, out var written))
            .IsEqualTo(OperationStatus.Done);
        await Assert.That(new string(destination, 0, written)).IsEqualTo("&lt;é");
        await Assert.That(encoder.Encode("<é".AsSpan(), new char[4], out consumed, out written))
            .IsEqualTo(OperationStatus.DestinationTooSmall);
        await Assert.That(consumed).IsEqualTo(1);
        await Assert.That(written).IsEqualTo(4);
        await Assert.That(encoder.Encode("éé".AsSpan(), new char[1], out consumed, out written))
            .IsEqualTo(OperationStatus.DestinationTooSmall);
        await Assert.That(consumed).IsEqualTo(1);
    }

    // System.Text.Json's usual setting for an application that writes Cyrillic text unescaped.
    [Test]
    public async Task JavaScriptEncoderTakesNamedRanges()
    {
        var encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic);
        await Assert.That(encoder.Encode("Привет <é>")).IsEqualTo("Привет \\u003C\\u00E9\\u003E");
    }

    private static async Task AssertEscapeStopsWhenFull(TextEncoder encoder, string input, string escaped)
    {
        var scalar = char.ConvertToUtf32(input, 0);
        await Assert.That(TryEncodeScalar(encoder, scalar, escaped.Length)).IsEqualTo(escaped).Because(escaped);

        var source = Encoding.UTF8.GetBytes(input);
        var exact = new byte[escaped.Length];
        await Assert.That(encoder.EncodeUtf8(source, exact, out var bytesConsumed, out var bytesWritten))
            .IsEqualTo(OperationStatus.Done).Because(escaped);
        await Assert.That(bytesConsumed).IsEqualTo(source.Length).Because(escaped);
        await Assert.That(Encoding.UTF8.GetString(exact, 0, bytesWritten)).IsEqualTo(escaped);

        // Every shorter destination is refused without writing, so each of the escapers' space checks is reached.
        for (var length = 0; length < escaped.Length; length++)
        {
            var because = $"{escaped} into {length}";
            if (length > 0)
            {
                await Assert.That(TryEncodeScalar(encoder, scalar, length)).IsNull().Because(because);
            }

            await Assert.That(encoder.Encode(input.AsSpan(), new char[length], out var charsConsumed, out var charsWritten))
                .IsEqualTo(OperationStatus.DestinationTooSmall).Because(because);
            await Assert.That(charsConsumed + charsWritten).IsEqualTo(0).Because(because);
            await Assert.That(encoder.EncodeUtf8(source, new byte[length], out bytesConsumed, out bytesWritten))
                .IsEqualTo(OperationStatus.DestinationTooSmall).Because(because);
            await Assert.That(bytesConsumed + bytesWritten).IsEqualTo(0).Because(because);
        }
    }

    // The escaped text, or null when the buffer is too small.
    private static unsafe string? TryEncodeScalar(TextEncoder encoder, int scalar, int bufferLength)
    {
        var buffer = new char[bufferLength];
        fixed (char* pointer = buffer)
        {
            return encoder.TryEncodeUnicodeScalar(scalar, pointer, bufferLength, out var written)
                ? new string(buffer, 0, written)
                : null;
        }
    }

    private static unsafe int FindFirstCharacterToEncode(TextEncoder encoder, string text)
    {
        fixed (char* pointer = text)
        {
            return encoder.FindFirstCharacterToEncode(pointer, text.Length);
        }
    }

    private static bool ThrowsArgumentNull(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (ArgumentNullException)
        {
            return true;
        }
    }
}
