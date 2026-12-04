// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Text
{
    internal static class SR
    {
        internal static string ArgumentOutOfRange_Range => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Range" : "Valid values are between {0} and {1}, inclusive.";
        internal static string ArgumentOutOfRange_GetByteCountOverflow => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_GetByteCountOverflow" : "Too many characters. The resulting number of bytes is larger than what can be returned as an int.";
        internal static string ArgumentOutOfRange_IndexCount => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexCount" : "Index and count must refer to a location within the string.";
        internal static string ArgumentOutOfRange_IndexCountBuffer => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexCountBuffer" : "Index and count must refer to a location within the buffer.";
        internal static string ArgumentOutOfRange_IndexMustBeLessOrEqual => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLessOrEqual" : "Index was out of range. Must be non-negative and less than or equal to the size of the collection.";
        internal static string Argument_EncodingConversionOverflowBytes => global::System.SR.UsingResourceKeys() ? "Argument_EncodingConversionOverflowBytes" : "The output byte buffer is too small to contain the encoded data, encoding codepage '{0}' and fallback '{1}'.";
        internal static string Argument_EncodingConversionOverflowChars => global::System.SR.UsingResourceKeys() ? "Argument_EncodingConversionOverflowChars" : "The output char buffer is too small to contain the decoded characters, encoding codepage '{0}' and fallback '{1}'.";
        internal static string Argument_InvalidCharSequenceNoIndex => global::System.SR.UsingResourceKeys() ? "Argument_InvalidCharSequenceNoIndex" : "String contains invalid Unicode code points.";

        internal static string Arg_EmptySpan => global::System.SR.UsingResourceKeys() ? "Arg_EmptySpan" : "Span may not be empty.";
        internal static string Arg_LongerThanSrcString => global::System.SR.UsingResourceKeys() ? "Arg_LongerThanSrcString" : "Source string was not long enough. Check sourceIndex and count.";
        internal static string ArgumentOutOfRange_Capacity => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Capacity" : "Capacity exceeds maximum capacity.";
        internal static string ArgumentOutOfRange_IndexLength => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexLength" : "Index and length must refer to a location within the string.";
        internal static string ArgumentOutOfRange_LengthGreaterThanCapacity => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_LengthGreaterThanCapacity" : "The length cannot be greater than the capacity.";
        internal static string ArgumentOutOfRange_OffsetOut => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_OffsetOut" : "Either offset did not refer to a position in the string, or there is an insufficient length of destination character array.";
        internal static string ArgumentOutOfRange_SmallCapacity => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_SmallCapacity" : "capacity was less than the current size.";
        internal static string ArgumentOutOfRange_StartIndexLargerThanLength => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_StartIndexLargerThanLength" : "startIndex cannot be larger than length of string.";
        internal static string InvalidOperation_ConcurrentOperationsNotSupported => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ConcurrentOperationsNotSupported" : "Operations that change non-concurrent collections must have exclusive access. A concurrent update was performed on this collection and corrupted its state. The collection's state is no longer correct.";
        internal static string Serialization_StringBuilderCapacity => global::System.SR.UsingResourceKeys() ? "Serialization_StringBuilderCapacity" : "The serialized Capacity property of StringBuilder must be positive, less than or equal to MaxCapacity and greater than or equal to the String length.";
        internal static string Serialization_StringBuilderMaxCapacity => global::System.SR.UsingResourceKeys() ? "Serialization_StringBuilderMaxCapacity" : "The serialized MaxCapacity property of StringBuilder must be positive and greater than or equal to the String length.";

        internal static string Arg_ArgumentException => global::System.SR.UsingResourceKeys() ? "Arg_ArgumentException" : "Value does not fall within the expected range.";
        internal static string Arg_MustBeRune => global::System.SR.UsingResourceKeys() ? "Arg_MustBeRune" : "Object must be of type Rune.";
        internal static string ArgumentOutOfRange_GetCharCountOverflow => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_GetCharCountOverflow" : "Too many bytes. The resulting number of chars is larger than what can be returned as an int.";
        internal static string ArgumentOutOfRange_NeedNonNegNum => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string Argument_CodepageNotSupported => global::System.SR.UsingResourceKeys() ? "Argument_CodepageNotSupported" : "{0} is not a supported code page.";
        internal static string Argument_ConversionOverflow => global::System.SR.UsingResourceKeys() ? "Argument_ConversionOverflow" : "Conversion buffer overflow.";
        internal static string Argument_EncoderFallbackNotEmpty => global::System.SR.UsingResourceKeys() ? "Argument_EncoderFallbackNotEmpty" : "Must complete Convert() operation or call Encoder.Reset() before calling GetBytes() or GetByteCount(). Encoder '{0}' fallback '{1}'.";
        internal static string Argument_EncodingNotSupported => global::System.SR.UsingResourceKeys() ? "Argument_EncodingNotSupported" : "'{0}' is not a supported encoding name. For information on defining a custom encoding, see the documentation for the Encoding.RegisterProvider method.";
        internal static string Argument_FallbackBufferNotEmpty => global::System.SR.UsingResourceKeys() ? "Argument_FallbackBufferNotEmpty" : "Cannot change fallback when buffer is not empty. Previous Convert() call left data in the fallback buffer.";
        internal static string Argument_InvalidCodePageBytesIndex => global::System.SR.UsingResourceKeys() ? "Argument_InvalidCodePageBytesIndex" : "Unable to translate bytes {0} at index {1} from specified code page to Unicode.";
        internal static string Argument_InvalidCodePageConversionIndex => global::System.SR.UsingResourceKeys() ? "Argument_InvalidCodePageConversionIndex" : "Unable to translate Unicode character \\\\u{0:X4} at index {1} to specified code page.";
        internal static string Argument_RecursiveFallback => global::System.SR.UsingResourceKeys() ? "Argument_RecursiveFallback" : "Recursive fallback not allowed for character \\\\u{0:X4}.";
        internal static string Argument_RecursiveFallbackBytes => global::System.SR.UsingResourceKeys() ? "Argument_RecursiveFallbackBytes" : "Recursive fallback not allowed for bytes {0}.";
        internal static string Encoding_UTF7_Disabled => global::System.SR.UsingResourceKeys() ? "Encoding_UTF7_Disabled" : "Support for UTF-7 is disabled. See {0} for more information.";
        internal static string Globalization_cp_1200 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_1200" : "Unicode";
        internal static string Globalization_cp_12000 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_12000" : "Unicode (UTF-32)";
        internal static string Globalization_cp_12001 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_12001" : "Unicode (UTF-32 Big-Endian)";
        internal static string Globalization_cp_1201 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_1201" : "Unicode (Big-Endian)";
        internal static string Globalization_cp_20127 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_20127" : "US-ASCII";
        internal static string Globalization_cp_28591 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_28591" : "Western European (ISO)";
        internal static string Globalization_cp_65000 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_65000" : "Unicode (UTF-7)";
        internal static string Globalization_cp_65001 => global::System.SR.UsingResourceKeys() ? "Globalization_cp_65001" : "Unicode (UTF-8)";
        internal static string InvalidOperation_ReadOnly => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ReadOnly" : "Instance is read-only.";
        internal static string NotSupported_NoCodepageData => global::System.SR.UsingResourceKeys() ? "NotSupported_NoCodepageData" : "No data is available for encoding {0}. For information on defining a custom encoding, see the documentation for the Encoding.RegisterProvider method.";
        internal static string NotSupported_UnseekableStream => global::System.SR.UsingResourceKeys() ? "NotSupported_UnseekableStream" : "Stream does not support seeking.";

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
    }
}
