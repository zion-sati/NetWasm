// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// System.Text.Encoding.CodePages's Strings.resx (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce). Each member
// answers with its message, or with its resource key under System.Resources.UseSystemResourceKeys, as upstream's
// generated members do.

namespace System
{
    internal static partial class SR
    {
        private static readonly bool s_usingResourceKeys = GetUsingResourceKeysSwitchValue();

        // This method is a target of ILLink substitution.
        private static bool GetUsingResourceKeysSwitchValue() => AppContext.TryGetSwitch("System.Resources.UseSystemResourceKeys", out bool usingResourceKeys) ? usingResourceKeys : false;

        // This method is used to decide if we need to append the exception message parameters to the message when calling SR.Format.
        // by default it returns the value of System.Resources.UseSystemResourceKeys AppContext switch or false if not specified.
        // Native code generators can replace the value this returns based on user input at the time of native code generation.
        // The trimming tools are also capable of replacing the value of this method when the application is being trimmed.
        internal static bool UsingResourceKeys() => s_usingResourceKeys;

        internal static string Format(string resourceFormat, object? p1)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1);
            }

            return string.Format(resourceFormat, p1);
        }

        internal static string Format(string resourceFormat, object? p1, object? p2)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2);
            }

            return string.Format(resourceFormat, p1, p2);
        }

        internal static string Format(string resourceFormat, object? p1, object? p2, object? p3)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2, p3);
            }

            return string.Format(resourceFormat, p1, p2, p3);
        }

        internal static string Format(string resourceFormat, params object?[]? args)
        {
            if (args != null)
            {
                if (UsingResourceKeys())
                {
                    return resourceFormat + ", " + string.Join(", ", args);
                }

                return string.Format(resourceFormat, args);
            }

            return resourceFormat;
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, object? p1)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1);
            }

            return string.Format(provider, resourceFormat, p1);
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, object? p1, object? p2)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2);
            }

            return string.Format(provider, resourceFormat, p1, p2);
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, object? p1, object? p2, object? p3)
        {
            if (UsingResourceKeys())
            {
                return string.Join(", ", resourceFormat, p1, p2, p3);
            }

            return string.Format(provider, resourceFormat, p1, p2, p3);
        }

        internal static string Format(IFormatProvider? provider, string resourceFormat, params object?[]? args)
        {
            if (args != null)
            {
                if (UsingResourceKeys())
                {
                    return resourceFormat + ", " + string.Join(", ", args);
                }

                return string.Format(provider, resourceFormat, args);
            }

            return resourceFormat;
        }


        internal static string ArgumentOutOfRange_NeedNonNegNum => UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string ArgumentOutOfRange_IndexCount => UsingResourceKeys() ? "ArgumentOutOfRange_IndexCount" : "Index and count must refer to a location within the string.";
        internal static string ArgumentOutOfRange_IndexCountBuffer => UsingResourceKeys() ? "ArgumentOutOfRange_IndexCountBuffer" : "Index and count must refer to a location within the buffer.";
        internal static string NotSupported_NoCodepageData => UsingResourceKeys() ? "NotSupported_NoCodepageData" : "No data is available for encoding {0}.";
        internal static string Argument_EncodingConversionOverflowBytes => UsingResourceKeys() ? "Argument_EncodingConversionOverflowBytes" : "The output byte buffer is too small to contain the encoded data, encoding '{0}' fallback '{1}'.";
        internal static string Argument_InvalidCharSequenceNoIndex => UsingResourceKeys() ? "Argument_InvalidCharSequenceNoIndex" : "String contains invalid Unicode code points.";
        internal static string ArgumentOutOfRange_GetByteCountOverflow => UsingResourceKeys() ? "ArgumentOutOfRange_GetByteCountOverflow" : "Too many characters. The resulting number of bytes is larger than what can be returned as an int.";
        internal static string Argument_EncodingConversionOverflowChars => UsingResourceKeys() ? "Argument_EncodingConversionOverflowChars" : "The output char buffer is too small to contain the decoded characters, encoding '{0}' fallback '{1}'.";
        internal static string ArgumentOutOfRange_GetCharCountOverflow => UsingResourceKeys() ? "ArgumentOutOfRange_GetCharCountOverflow" : "Too many bytes. The resulting number of chars is larger than what can be returned as an int.";
        internal static string Argument_EncoderFallbackNotEmpty => UsingResourceKeys() ? "Argument_EncoderFallbackNotEmpty" : "Must complete Convert() operation or call Encoder.Reset() before calling GetBytes() or GetByteCount(). Encoder '{0}' fallback '{1}'.";
        internal static string Argument_RecursiveFallback => UsingResourceKeys() ? "Argument_RecursiveFallback" : "Recursive fallback not allowed for character \\\\u{0:X4}.";
        internal static string Argument_RecursiveFallbackBytes => UsingResourceKeys() ? "Argument_RecursiveFallbackBytes" : "Recursive fallback not allowed for bytes {0}.";
        internal static string ArgumentOutOfRange_Range => UsingResourceKeys() ? "ArgumentOutOfRange_Range" : "Valid values are between {0} and {1}, inclusive.";
        internal static string Argument_CodepageNotSupported => UsingResourceKeys() ? "Argument_CodepageNotSupported" : "{0} is not a supported code page.";
        internal static string ArgumentOutOfRange_IndexMustBeLess => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string ArgumentOutOfRange_IndexMustBeLessOrEqual => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLessOrEqual" : "Index was out of range. Must be non-negative and less than or equal to the size of the collection.";
        internal static string MissingEncodingNameResource => UsingResourceKeys() ? "MissingEncodingNameResource" : "Could not find a resource entry for the encoding codepage '{0} - {1}'";
        internal static string Globalization_cp_37 => UsingResourceKeys() ? "Globalization_cp_37" : "IBM EBCDIC (US-Canada)";
        internal static string Globalization_cp_437 => UsingResourceKeys() ? "Globalization_cp_437" : "OEM United States";
        internal static string Globalization_cp_500 => UsingResourceKeys() ? "Globalization_cp_500" : "IBM EBCDIC (International)";
        internal static string Globalization_cp_708 => UsingResourceKeys() ? "Globalization_cp_708" : "Arabic (ASMO 708)";
        internal static string Globalization_cp_720 => UsingResourceKeys() ? "Globalization_cp_720" : "Arabic (DOS)";
        internal static string Globalization_cp_737 => UsingResourceKeys() ? "Globalization_cp_737" : "Greek (DOS)";
        internal static string Globalization_cp_775 => UsingResourceKeys() ? "Globalization_cp_775" : "Baltic (DOS)";
        internal static string Globalization_cp_850 => UsingResourceKeys() ? "Globalization_cp_850" : "Western European (DOS)";
        internal static string Globalization_cp_852 => UsingResourceKeys() ? "Globalization_cp_852" : "Central European (DOS)";
        internal static string Globalization_cp_855 => UsingResourceKeys() ? "Globalization_cp_855" : "OEM Cyrillic";
        internal static string Globalization_cp_857 => UsingResourceKeys() ? "Globalization_cp_857" : "Turkish (DOS)";
        internal static string Globalization_cp_858 => UsingResourceKeys() ? "Globalization_cp_858" : "OEM Multilingual Latin I";
        internal static string Globalization_cp_860 => UsingResourceKeys() ? "Globalization_cp_860" : "Portuguese (DOS)";
        internal static string Globalization_cp_861 => UsingResourceKeys() ? "Globalization_cp_861" : "Icelandic (DOS)";
        internal static string Globalization_cp_862 => UsingResourceKeys() ? "Globalization_cp_862" : "Hebrew (DOS)";
        internal static string Globalization_cp_863 => UsingResourceKeys() ? "Globalization_cp_863" : "French Canadian (DOS)";
        internal static string Globalization_cp_864 => UsingResourceKeys() ? "Globalization_cp_864" : "Arabic (864)";
        internal static string Globalization_cp_865 => UsingResourceKeys() ? "Globalization_cp_865" : "Nordic (DOS)";
        internal static string Globalization_cp_866 => UsingResourceKeys() ? "Globalization_cp_866" : "Cyrillic (DOS)";
        internal static string Globalization_cp_869 => UsingResourceKeys() ? "Globalization_cp_869" : "Greek, Modern (DOS)";
        internal static string Globalization_cp_870 => UsingResourceKeys() ? "Globalization_cp_870" : "IBM EBCDIC (Multilingual Latin-2)";
        internal static string Globalization_cp_874 => UsingResourceKeys() ? "Globalization_cp_874" : "Thai (Windows)";
        internal static string Globalization_cp_875 => UsingResourceKeys() ? "Globalization_cp_875" : "IBM EBCDIC (Greek Modern)";
        internal static string Globalization_cp_932 => UsingResourceKeys() ? "Globalization_cp_932" : "Japanese (Shift-JIS)";
        internal static string Globalization_cp_936 => UsingResourceKeys() ? "Globalization_cp_936" : "Chinese Simplified (GB2312)";
        internal static string Globalization_cp_949 => UsingResourceKeys() ? "Globalization_cp_949" : "Korean";
        internal static string Globalization_cp_950 => UsingResourceKeys() ? "Globalization_cp_950" : "Chinese Traditional (Big5)";
        internal static string Globalization_cp_1026 => UsingResourceKeys() ? "Globalization_cp_1026" : "IBM EBCDIC (Turkish Latin-5)";
        internal static string Globalization_cp_1047 => UsingResourceKeys() ? "Globalization_cp_1047" : "IBM Latin-1";
        internal static string Globalization_cp_1140 => UsingResourceKeys() ? "Globalization_cp_1140" : "IBM EBCDIC (US-Canada-Euro)";
        internal static string Globalization_cp_1141 => UsingResourceKeys() ? "Globalization_cp_1141" : "IBM EBCDIC (Germany-Euro)";
        internal static string Globalization_cp_1142 => UsingResourceKeys() ? "Globalization_cp_1142" : "IBM EBCDIC (Denmark-Norway-Euro)";
        internal static string Globalization_cp_1143 => UsingResourceKeys() ? "Globalization_cp_1143" : "IBM EBCDIC (Finland-Sweden-Euro)";
        internal static string Globalization_cp_1144 => UsingResourceKeys() ? "Globalization_cp_1144" : "IBM EBCDIC (Italy-Euro)";
        internal static string Globalization_cp_1145 => UsingResourceKeys() ? "Globalization_cp_1145" : "IBM EBCDIC (Spain-Euro)";
        internal static string Globalization_cp_1146 => UsingResourceKeys() ? "Globalization_cp_1146" : "IBM EBCDIC (UK-Euro)";
        internal static string Globalization_cp_1147 => UsingResourceKeys() ? "Globalization_cp_1147" : "IBM EBCDIC (France-Euro)";
        internal static string Globalization_cp_1148 => UsingResourceKeys() ? "Globalization_cp_1148" : "IBM EBCDIC (International-Euro)";
        internal static string Globalization_cp_1149 => UsingResourceKeys() ? "Globalization_cp_1149" : "IBM EBCDIC (Icelandic-Euro)";
        internal static string Globalization_cp_1250 => UsingResourceKeys() ? "Globalization_cp_1250" : "Central European (Windows)";
        internal static string Globalization_cp_1251 => UsingResourceKeys() ? "Globalization_cp_1251" : "Cyrillic (Windows)";
        internal static string Globalization_cp_1252 => UsingResourceKeys() ? "Globalization_cp_1252" : "Western European (Windows)";
        internal static string Globalization_cp_1253 => UsingResourceKeys() ? "Globalization_cp_1253" : "Greek (Windows)";
        internal static string Globalization_cp_1254 => UsingResourceKeys() ? "Globalization_cp_1254" : "Turkish (Windows)";
        internal static string Globalization_cp_1255 => UsingResourceKeys() ? "Globalization_cp_1255" : "Hebrew (Windows)";
        internal static string Globalization_cp_1256 => UsingResourceKeys() ? "Globalization_cp_1256" : "Arabic (Windows)";
        internal static string Globalization_cp_1257 => UsingResourceKeys() ? "Globalization_cp_1257" : "Baltic (Windows)";
        internal static string Globalization_cp_1258 => UsingResourceKeys() ? "Globalization_cp_1258" : "Vietnamese (Windows)";
        internal static string Globalization_cp_1361 => UsingResourceKeys() ? "Globalization_cp_1361" : "Korean (Johab)";
        internal static string Globalization_cp_10000 => UsingResourceKeys() ? "Globalization_cp_10000" : "Western European (Mac)";
        internal static string Globalization_cp_10001 => UsingResourceKeys() ? "Globalization_cp_10001" : "Japanese (Mac)";
        internal static string Globalization_cp_10002 => UsingResourceKeys() ? "Globalization_cp_10002" : "Chinese Traditional (Mac)";
        internal static string Globalization_cp_10003 => UsingResourceKeys() ? "Globalization_cp_10003" : "Korean (Mac)";
        internal static string Globalization_cp_10004 => UsingResourceKeys() ? "Globalization_cp_10004" : "Arabic (Mac)";
        internal static string Globalization_cp_10005 => UsingResourceKeys() ? "Globalization_cp_10005" : "Hebrew (Mac)";
        internal static string Globalization_cp_10006 => UsingResourceKeys() ? "Globalization_cp_10006" : "Greek (Mac)";
        internal static string Globalization_cp_10007 => UsingResourceKeys() ? "Globalization_cp_10007" : "Cyrillic (Mac)";
        internal static string Globalization_cp_10008 => UsingResourceKeys() ? "Globalization_cp_10008" : "Chinese Simplified (Mac)";
        internal static string Globalization_cp_10010 => UsingResourceKeys() ? "Globalization_cp_10010" : "Romanian (Mac)";
        internal static string Globalization_cp_10017 => UsingResourceKeys() ? "Globalization_cp_10017" : "Ukrainian (Mac)";
        internal static string Globalization_cp_10021 => UsingResourceKeys() ? "Globalization_cp_10021" : "Thai (Mac)";
        internal static string Globalization_cp_10029 => UsingResourceKeys() ? "Globalization_cp_10029" : "Central European (Mac)";
        internal static string Globalization_cp_10079 => UsingResourceKeys() ? "Globalization_cp_10079" : "Icelandic (Mac)";
        internal static string Globalization_cp_10081 => UsingResourceKeys() ? "Globalization_cp_10081" : "Turkish (Mac)";
        internal static string Globalization_cp_10082 => UsingResourceKeys() ? "Globalization_cp_10082" : "Croatian (Mac)";
        internal static string Globalization_cp_20000 => UsingResourceKeys() ? "Globalization_cp_20000" : "Chinese Traditional (CNS)";
        internal static string Globalization_cp_20001 => UsingResourceKeys() ? "Globalization_cp_20001" : "TCA Taiwan";
        internal static string Globalization_cp_20002 => UsingResourceKeys() ? "Globalization_cp_20002" : "Chinese Traditional (Eten)";
        internal static string Globalization_cp_20003 => UsingResourceKeys() ? "Globalization_cp_20003" : "IBM5550 Taiwan";
        internal static string Globalization_cp_20004 => UsingResourceKeys() ? "Globalization_cp_20004" : "TeleText Taiwan";
        internal static string Globalization_cp_20005 => UsingResourceKeys() ? "Globalization_cp_20005" : "Wang Taiwan";
        internal static string Globalization_cp_20105 => UsingResourceKeys() ? "Globalization_cp_20105" : "Western European (IA5)";
        internal static string Globalization_cp_20106 => UsingResourceKeys() ? "Globalization_cp_20106" : "German (IA5)";
        internal static string Globalization_cp_20107 => UsingResourceKeys() ? "Globalization_cp_20107" : "Swedish (IA5)";
        internal static string Globalization_cp_20108 => UsingResourceKeys() ? "Globalization_cp_20108" : "Norwegian (IA5)";
        internal static string Globalization_cp_20261 => UsingResourceKeys() ? "Globalization_cp_20261" : "T.61";
        internal static string Globalization_cp_20269 => UsingResourceKeys() ? "Globalization_cp_20269" : "ISO-6937";
        internal static string Globalization_cp_20273 => UsingResourceKeys() ? "Globalization_cp_20273" : "IBM EBCDIC (Germany)";
        internal static string Globalization_cp_20277 => UsingResourceKeys() ? "Globalization_cp_20277" : "IBM EBCDIC (Denmark-Norway)";
        internal static string Globalization_cp_20278 => UsingResourceKeys() ? "Globalization_cp_20278" : "IBM EBCDIC (Finland-Sweden)";
        internal static string Globalization_cp_20280 => UsingResourceKeys() ? "Globalization_cp_20280" : "IBM EBCDIC (Italy)";
        internal static string Globalization_cp_20284 => UsingResourceKeys() ? "Globalization_cp_20284" : "IBM EBCDIC (Spain)";
        internal static string Globalization_cp_20285 => UsingResourceKeys() ? "Globalization_cp_20285" : "IBM EBCDIC (UK)";
        internal static string Globalization_cp_20290 => UsingResourceKeys() ? "Globalization_cp_20290" : "IBM EBCDIC (Japanese katakana)";
        internal static string Globalization_cp_20297 => UsingResourceKeys() ? "Globalization_cp_20297" : "IBM EBCDIC (France)";
        internal static string Globalization_cp_20420 => UsingResourceKeys() ? "Globalization_cp_20420" : "IBM EBCDIC (Arabic)";
        internal static string Globalization_cp_20423 => UsingResourceKeys() ? "Globalization_cp_20423" : "IBM EBCDIC (Greek)";
        internal static string Globalization_cp_20424 => UsingResourceKeys() ? "Globalization_cp_20424" : "IBM EBCDIC (Hebrew)";
        internal static string Globalization_cp_20833 => UsingResourceKeys() ? "Globalization_cp_20833" : "IBM EBCDIC (Korean Extended)";
        internal static string Globalization_cp_20838 => UsingResourceKeys() ? "Globalization_cp_20838" : "IBM EBCDIC (Thai)";
        internal static string Globalization_cp_20866 => UsingResourceKeys() ? "Globalization_cp_20866" : "Cyrillic (KOI8-R)";
        internal static string Globalization_cp_20871 => UsingResourceKeys() ? "Globalization_cp_20871" : "IBM EBCDIC (Icelandic)";
        internal static string Globalization_cp_20880 => UsingResourceKeys() ? "Globalization_cp_20880" : "IBM EBCDIC (Cyrillic Russian)";
        internal static string Globalization_cp_20905 => UsingResourceKeys() ? "Globalization_cp_20905" : "IBM EBCDIC (Turkish)";
        internal static string Globalization_cp_20924 => UsingResourceKeys() ? "Globalization_cp_20924" : "IBM Latin-1";
        internal static string Globalization_cp_20932 => UsingResourceKeys() ? "Globalization_cp_20932" : "Japanese (JIS 0208-1990 and 0212-1990)";
        internal static string Globalization_cp_20936 => UsingResourceKeys() ? "Globalization_cp_20936" : "Chinese Simplified (GB2312-80)";
        internal static string Globalization_cp_20949 => UsingResourceKeys() ? "Globalization_cp_20949" : "Korean Wansung";
        internal static string Globalization_cp_21025 => UsingResourceKeys() ? "Globalization_cp_21025" : "IBM EBCDIC (Cyrillic Serbian-Bulgarian)";
        internal static string Globalization_cp_21027 => UsingResourceKeys() ? "Globalization_cp_21027" : "Ext Alpha Lowercase";
        internal static string Globalization_cp_21866 => UsingResourceKeys() ? "Globalization_cp_21866" : "Cyrillic (KOI8-U)";
        internal static string Globalization_cp_28592 => UsingResourceKeys() ? "Globalization_cp_28592" : "Central European (ISO)";
        internal static string Globalization_cp_28593 => UsingResourceKeys() ? "Globalization_cp_28593" : "Latin 3 (ISO)";
        internal static string Globalization_cp_28594 => UsingResourceKeys() ? "Globalization_cp_28594" : "Baltic (ISO)";
        internal static string Globalization_cp_28595 => UsingResourceKeys() ? "Globalization_cp_28595" : "Cyrillic (ISO)";
        internal static string Globalization_cp_28596 => UsingResourceKeys() ? "Globalization_cp_28596" : "Arabic (ISO)";
        internal static string Globalization_cp_28597 => UsingResourceKeys() ? "Globalization_cp_28597" : "Greek (ISO)";
        internal static string Globalization_cp_28598 => UsingResourceKeys() ? "Globalization_cp_28598" : "Hebrew (ISO-Visual)";
        internal static string Globalization_cp_28599 => UsingResourceKeys() ? "Globalization_cp_28599" : "Turkish (ISO)";
        internal static string Globalization_cp_28603 => UsingResourceKeys() ? "Globalization_cp_28603" : "Estonian (ISO)";
        internal static string Globalization_cp_28605 => UsingResourceKeys() ? "Globalization_cp_28605" : "Latin 9 (ISO)";
        internal static string Globalization_cp_29001 => UsingResourceKeys() ? "Globalization_cp_29001" : "Europa";
        internal static string Globalization_cp_38598 => UsingResourceKeys() ? "Globalization_cp_38598" : "Hebrew (ISO-Logical)";
        internal static string Globalization_cp_50000 => UsingResourceKeys() ? "Globalization_cp_50000" : "User Defined";
        internal static string Globalization_cp_50220 => UsingResourceKeys() ? "Globalization_cp_50220" : "Japanese (JIS)";
        internal static string Globalization_cp_50221 => UsingResourceKeys() ? "Globalization_cp_50221" : "Japanese (JIS-Allow 1 byte Kana)";
        internal static string Globalization_cp_50222 => UsingResourceKeys() ? "Globalization_cp_50222" : "Japanese (JIS-Allow 1 byte Kana - SO/SI)";
        internal static string Globalization_cp_50225 => UsingResourceKeys() ? "Globalization_cp_50225" : "Korean (ISO)";
        internal static string Globalization_cp_50227 => UsingResourceKeys() ? "Globalization_cp_50227" : "Chinese Simplified (ISO-2022)";
        internal static string Globalization_cp_50229 => UsingResourceKeys() ? "Globalization_cp_50229" : "Chinese Traditional (ISO-2022)";
        internal static string Globalization_cp_50930 => UsingResourceKeys() ? "Globalization_cp_50930" : "IBM EBCDIC (Japanese and Japanese Katakana)";
        internal static string Globalization_cp_50931 => UsingResourceKeys() ? "Globalization_cp_50931" : "IBM EBCDIC (Japanese and US-Canada)";
        internal static string Globalization_cp_50933 => UsingResourceKeys() ? "Globalization_cp_50933" : "IBM EBCDIC (Korean and Korean Extended)";
        internal static string Globalization_cp_50935 => UsingResourceKeys() ? "Globalization_cp_50935" : "IBM EBCDIC (Simplified Chinese)";
        internal static string Globalization_cp_50937 => UsingResourceKeys() ? "Globalization_cp_50937" : "IBM EBCDIC (Traditional Chinese)";
        internal static string Globalization_cp_50939 => UsingResourceKeys() ? "Globalization_cp_50939" : "IBM EBCDIC (Japanese and Japanese-Latin)";
        internal static string Globalization_cp_51932 => UsingResourceKeys() ? "Globalization_cp_51932" : "Japanese (EUC)";
        internal static string Globalization_cp_51936 => UsingResourceKeys() ? "Globalization_cp_51936" : "Chinese Simplified (EUC)";
        internal static string Globalization_cp_51949 => UsingResourceKeys() ? "Globalization_cp_51949" : "Korean (EUC)";
        internal static string Globalization_cp_52936 => UsingResourceKeys() ? "Globalization_cp_52936" : "Chinese Simplified (HZ)";
        internal static string Globalization_cp_54936 => UsingResourceKeys() ? "Globalization_cp_54936" : "Chinese Simplified (GB18030)";
        internal static string Globalization_cp_57002 => UsingResourceKeys() ? "Globalization_cp_57002" : "ISCII Devanagari";
        internal static string Globalization_cp_57003 => UsingResourceKeys() ? "Globalization_cp_57003" : "ISCII Bengali";
        internal static string Globalization_cp_57004 => UsingResourceKeys() ? "Globalization_cp_57004" : "ISCII Tamil";
        internal static string Globalization_cp_57005 => UsingResourceKeys() ? "Globalization_cp_57005" : "ISCII Telugu";
        internal static string Globalization_cp_57006 => UsingResourceKeys() ? "Globalization_cp_57006" : "ISCII Assamese";
        internal static string Globalization_cp_57007 => UsingResourceKeys() ? "Globalization_cp_57007" : "ISCII Oriya";
        internal static string Globalization_cp_57008 => UsingResourceKeys() ? "Globalization_cp_57008" : "ISCII Kannada";
        internal static string Globalization_cp_57009 => UsingResourceKeys() ? "Globalization_cp_57009" : "ISCII Malayalam";
        internal static string Globalization_cp_57010 => UsingResourceKeys() ? "Globalization_cp_57010" : "ISCII Gujarati";
        internal static string Globalization_cp_57011 => UsingResourceKeys() ? "Globalization_cp_57011" : "ISCII Punjabi";
    }
}
