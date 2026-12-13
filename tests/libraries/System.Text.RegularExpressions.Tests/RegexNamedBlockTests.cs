// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.RegularExpressions.Tests;

// Every name in RegexCharClass's property table (the Unicode blocks of \p{IsXxx} and the internal _xml sets) matches
// the same chars as on .NET. Each expected value is the number of U+0000..U+FFFF chars \p{name} matches and an
// FNV-1a hash of them, computed with desktop .NET 11's Regex; the desktop lane checks them against .NET again.
public sealed class RegexNamedBlockTests
{
    private static readonly Dictionary<string, (int Count, uint Hash)> s_expected = new()
    {
        ["IsAlphabeticPresentationForms"] = (80, 0x4E670F55u),
        ["IsArabic"] = (256, 0x22D2E4C5u),
        ["IsArabicExtended-A"] = (96, 0x8AD626A5u),
        ["IsArabicExtended-B"] = (48, 0xF4FA7DB5u),
        ["IsArabicPresentationForms-A"] = (688, 0x75354B35u),
        ["IsArabicPresentationForms-B"] = (144, 0xA216AF95u),
        ["IsArabicSupplement"] = (48, 0xC7D252B5u),
        ["IsArmenian"] = (96, 0xD793A4A5u),
        ["IsArrows"] = (112, 0xA1D552F5u),
        ["IsBalinese"] = (128, 0x71208245u),
        ["IsBamum"] = (96, 0x7C843AA5u),
        ["IsBasicLatin"] = (128, 0x28D4A845u),
        ["IsBatak"] = (64, 0xD067BD05u),
        ["IsBengali"] = (128, 0xA487E445u),
        ["IsBlockElements"] = (32, 0xF06B5165u),
        ["IsBopomofo"] = (48, 0x8485EFB5u),
        ["IsBopomofoExtended"] = (32, 0xE7397B65u),
        ["IsBoxDrawing"] = (128, 0x1014EA45u),
        ["IsBraillePatterns"] = (256, 0x3CD1A8C5u),
        ["IsBuginese"] = (32, 0x00984565u),
        ["IsBuhid"] = (32, 0xDF17AF65u),
        ["IsCJKCompatibility"] = (256, 0xC8EADCC5u),
        ["IsCJKCompatibilityForms"] = (32, 0xC2406465u),
        ["IsCJKCompatibilityIdeographs"] = (512, 0x9B024FC5u),
        ["IsCJKRadicalsSupplement"] = (128, 0x7F3F4A45u),
        ["IsCJKStrokes"] = (48, 0x769026B5u),
        ["IsCJKSymbolsandPunctuation"] = (64, 0xCA572905u),
        ["IsCJKUnifiedIdeographs"] = (20992, 0x5EFF83C5u),
        ["IsCJKUnifiedIdeographsExtensionA"] = (6592, 0x69991C85u),
        ["IsCham"] = (96, 0xE9D716A5u),
        ["IsCherokee"] = (96, 0xAEE102A5u),
        ["IsCherokeeSupplement"] = (80, 0xD375D255u),
        ["IsCombiningDiacriticalMarks"] = (112, 0x9D6EB0F5u),
        ["IsCombiningDiacriticalMarksExtended"] = (80, 0xC3266B55u),
        ["IsCombiningDiacriticalMarksSupplement"] = (64, 0xF25AA105u),
        ["IsCombiningDiacriticalMarksforSymbols"] = (48, 0x91590FB5u),
        ["IsCombiningHalfMarks"] = (16, 0xBF40F215u),
        ["IsCombiningMarksforSymbols"] = (48, 0x91590FB5u),
        ["IsCommonIndicNumberForms"] = (16, 0x4172BB15u),
        ["IsControlPictures"] = (64, 0x70375905u),
        ["IsCoptic"] = (128, 0xED442A45u),
        ["IsCurrencySymbols"] = (48, 0x2E9E74B5u),
        ["IsCyrillic"] = (256, 0x933F20C5u),
        ["IsCyrillicExtended-A"] = (32, 0x70D70B65u),
        ["IsCyrillicExtended-B"] = (96, 0x51A6AAA5u),
        ["IsCyrillicExtended-C"] = (16, 0xE33F9F15u),
        ["IsCyrillicSupplement"] = (48, 0x4417CFB5u),
        ["IsDevanagari"] = (128, 0x21042A45u),
        ["IsDevanagariExtended"] = (32, 0xC1CA9965u),
        ["IsDingbats"] = (192, 0x2E954D85u),
        ["IsEnclosedAlphanumerics"] = (160, 0x2E12DFE5u),
        ["IsEnclosedCJKLettersandMonths"] = (256, 0x7D0F74C5u),
        ["IsEthiopic"] = (384, 0x07AE7145u),
        ["IsEthiopicExtended"] = (96, 0x917ED2A5u),
        ["IsEthiopicExtended-A"] = (48, 0xD51D3FB5u),
        ["IsEthiopicSupplement"] = (32, 0x6C3D6D65u),
        ["IsGeneralPunctuation"] = (112, 0x48E270F5u),
        ["IsGeometricShapes"] = (96, 0x2BBE36A5u),
        ["IsGeorgian"] = (96, 0x177416A5u),
        ["IsGeorgianExtended"] = (48, 0xFFC485B5u),
        ["IsGeorgianSupplement"] = (48, 0x9A25EFB5u),
        ["IsGlagolitic"] = (96, 0x7AAB12A5u),
        ["IsGreek"] = (144, 0xF049FD95u),
        ["IsGreekExtended"] = (256, 0xA961CCC5u),
        ["IsGreekandCoptic"] = (144, 0xF049FD95u),
        ["IsGujarati"] = (128, 0x7BE41245u),
        ["IsGurmukhi"] = (128, 0x33699445u),
        ["IsHalfwidthandFullwidthForms"] = (240, 0x5E1C1A75u),
        ["IsHangulCompatibilityJamo"] = (96, 0xDEEB94A5u),
        ["IsHangulJamo"] = (256, 0xDBCE70C5u),
        ["IsHangulJamoExtended-A"] = (32, 0xFB070765u),
        ["IsHangulJamoExtended-B"] = (80, 0x6E2B7155u),
        ["IsHangulSyllables"] = (11184, 0x151E1C35u),
        ["IsHanunoo"] = (32, 0xD472FD65u),
        ["IsHebrew"] = (112, 0x5F92A2F5u),
        ["IsHighPrivateUseSurrogates"] = (128, 0x5DC7C845u),
        ["IsHighSurrogates"] = (896, 0xB7E0BF45u),
        ["IsHiragana"] = (96, 0x57567AA5u),
        ["IsIPAExtensions"] = (96, 0x180228A5u),
        ["IsIdeographicDescriptionCharacters"] = (16, 0x27540415u),
        ["IsJavanese"] = (96, 0x8B5F92A5u),
        ["IsKanbun"] = (16, 0x69727B15u),
        ["IsKangxiRadicals"] = (224, 0xAB630F25u),
        ["IsKannada"] = (128, 0x5AF2EA45u),
        ["IsKatakana"] = (96, 0xEC3C56A5u),
        ["IsKatakanaPhoneticExtensions"] = (16, 0x09AC8815u),
        ["IsKayahLi"] = (48, 0xF248AFB5u),
        ["IsKhmer"] = (128, 0x6585E845u),
        ["IsKhmerSymbols"] = (32, 0x73272B65u),
        ["IsLao"] = (128, 0xF210CA45u),
        ["IsLatin-1Supplement"] = (128, 0x5FDA0245u),
        ["IsLatinExtended-A"] = (128, 0xA869BA45u),
        ["IsLatinExtended-B"] = (208, 0xCE52E9D5u),
        ["IsLatinExtended-C"] = (32, 0x43290965u),
        ["IsLatinExtended-D"] = (224, 0x6B4D7F25u),
        ["IsLatinExtended-E"] = (64, 0xC5878B05u),
        ["IsLatinExtendedAdditional"] = (256, 0x6FD624C5u),
        ["IsLepcha"] = (80, 0x28C21B55u),
        ["IsLetterlikeSymbols"] = (80, 0x65A02B55u),
        ["IsLimbu"] = (80, 0xFF4ACB55u),
        ["IsLisu"] = (48, 0xAB4A67B5u),
        ["IsLowSurrogates"] = (1024, 0x955F39C5u),
        ["IsMalayalam"] = (128, 0x00377A45u),
        ["IsMandaic"] = (32, 0x4AE45B65u),
        ["IsMathematicalOperators"] = (256, 0x5A7F94C5u),
        ["IsMeeteiMayek"] = (64, 0x8F1D3D05u),
        ["IsMeeteiMayekExtensions"] = (32, 0x81158565u),
        ["IsMiscellaneousMathematicalSymbols-A"] = (48, 0xFFB1EAB5u),
        ["IsMiscellaneousMathematicalSymbols-B"] = (128, 0xFB59A445u),
        ["IsMiscellaneousSymbols"] = (256, 0x2981A4C5u),
        ["IsMiscellaneousSymbolsandArrows"] = (256, 0xB5EFECC5u),
        ["IsMiscellaneousTechnical"] = (256, 0xB7E09CC5u),
        ["IsModifierToneLetters"] = (32, 0x32087165u),
        ["IsMongolian"] = (176, 0x6349DB35u),
        ["IsMyanmar"] = (160, 0x24B453E5u),
        ["IsMyanmarExtended-A"] = (32, 0xBD2A0165u),
        ["IsMyanmarExtended-B"] = (32, 0xD54E8B65u),
        ["IsNKo"] = (64, 0xDC359D05u),
        ["IsNewTaiLue"] = (96, 0x62E8B2A5u),
        ["IsNumberForms"] = (64, 0x27AFDC05u),
        ["IsOgham"] = (32, 0xCF772565u),
        ["IsOlChiki"] = (48, 0xE5BE00B5u),
        ["IsOpticalCharacterRecognition"] = (32, 0x94171365u),
        ["IsOriya"] = (128, 0xD32CA245u),
        ["IsPhags-pa"] = (64, 0x0474C505u),
        ["IsPhoneticExtensions"] = (128, 0xF8A4DA45u),
        ["IsPhoneticExtensionsSupplement"] = (64, 0x6D532D05u),
        ["IsPrivateUse"] = (6400, 0x6BA690C5u),
        ["IsPrivateUseArea"] = (6400, 0x6BA690C5u),
        ["IsRejang"] = (48, 0x68CFF3B5u),
        ["IsRunic"] = (96, 0x8AF65AA5u),
        ["IsSamaritan"] = (64, 0x2835B905u),
        ["IsSaurashtra"] = (96, 0xF2E006A5u),
        ["IsSinhala"] = (128, 0x63024C45u),
        ["IsSmallFormVariants"] = (32, 0xCCA50E65u),
        ["IsSpacingModifierLetters"] = (80, 0xB0485B55u),
        ["IsSpecials"] = (16, 0x75894415u),
        ["IsSundanese"] = (64, 0x4A51A105u),
        ["IsSundaneseSupplement"] = (16, 0x00BF3915u),
        ["IsSuperscriptsandSubscripts"] = (48, 0x7825FDB5u),
        ["IsSupplementalArrows-A"] = (16, 0x9F549415u),
        ["IsSupplementalArrows-B"] = (128, 0xA2576A45u),
        ["IsSupplementalMathematicalOperators"] = (256, 0xC0A794C5u),
        ["IsSupplementalPunctuation"] = (128, 0x22721445u),
        ["IsSylotiNagri"] = (48, 0xD2EEFDB5u),
        ["IsSyriac"] = (80, 0x4504BF55u),
        ["IsSyriacSupplement"] = (16, 0x5C8BF115u),
        ["IsTagalog"] = (32, 0xEF045165u),
        ["IsTagbanwa"] = (32, 0x5C019365u),
        ["IsTaiLe"] = (48, 0x94C2E2B5u),
        ["IsTaiTham"] = (144, 0xB2AE4895u),
        ["IsTaiViet"] = (96, 0x4EC9D6A5u),
        ["IsTamil"] = (128, 0x39D60845u),
        ["IsTelugu"] = (128, 0x1E707045u),
        ["IsThaana"] = (64, 0xCBE26905u),
        ["IsThai"] = (128, 0xA972D445u),
        ["IsTibetan"] = (256, 0x7FDE4CC5u),
        ["IsTifinagh"] = (80, 0x60CB7455u),
        ["IsUnifiedCanadianAboriginalSyllabics"] = (640, 0xEFA06A45u),
        ["IsUnifiedCanadianAboriginalSyllabicsExtended"] = (80, 0x28ACFF55u),
        ["IsVai"] = (320, 0xB3BBC005u),
        ["IsVariationSelectors"] = (16, 0xB7E4BA15u),
        ["IsVedicExtensions"] = (48, 0x92B8A7B5u),
        ["IsVerticalForms"] = (16, 0xE15BD715u),
        ["IsYiRadicals"] = (64, 0x4D540905u),
        ["IsYiSyllables"] = (1168, 0xEB4D0B95u),
        ["IsYijingHexagramSymbols"] = (64, 0x871A4105u),
        ["_xmlC"] = (35042, 0x705DD418u),
        ["_xmlD"] = (198, 0x0ADA00C7u),
        ["_xmlI"] = (34516, 0xF29D11B5u),
        ["_xmlW"] = (49805, 0x0CB54199u),
    };

    [Test]
    public async Task EveryNamedBlockMatchesTheSameCharsAsDotNet()
    {
        var all = new StringBuilder(65536);
        for (int c = 0; c < 65536; c++)
        {
            all.Append((char)c);
        }

        string text = all.ToString();
        var differences = new List<string>();
        foreach (KeyValuePair<string, (int Count, uint Hash)> block in s_expected)
        {
            string kept = Regex.Replace(text, $@"\P{{{block.Key}}}", "");
            uint hash = 2166136261;
            foreach (char ch in kept)
            {
                hash = (hash ^ ch) * 16777619;
            }

            if (kept.Length != block.Value.Count || hash != block.Value.Hash)
            {
                differences.Add($"{block.Key}: {kept.Length} chars, hash 0x{hash:X8}");
            }
        }

        await Assert.That(s_expected.Count).IsEqualTo(171);
        await Assert.That(string.Join("; ", differences)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task BlockNamesAreExactAndCaseSensitive()
    {
        await Assert.That(Regex.IsMatch("\uFB00", @"^\p{IsAlphabeticPresentationForms}$")).IsTrue();
        await Assert.That(Regex.IsMatch("\uFFF0", @"^\p{IsSpecials}$")).IsTrue();
        await Assert.That(Regex.IsMatch("A", @"^\P{IsArabic}$")).IsTrue();
        await Assert.That(Regex.IsMatch("\u0600", @"^[\p{IsArabic}-[\u0600]]$")).IsFalse();

        foreach (string name in new[] { "isArabic", "IsArabicc", "IsArabi", "Is", "_xml", "IsNotABlock" })
        {
            RegexParseException? error = null;
            try
            {
                _ = new Regex($@"\p{{{name}}}");
            }
            catch (RegexParseException e)
            {
                error = e;
            }

            await Assert.That(error?.Error).IsEqualTo(RegexParseError.UnrecognizedUnicodeProperty);
        }
    }
}
