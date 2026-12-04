// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Globalization
{
    internal static class SR
    {
        internal static string Arg_ArgumentOutOfRangeException => global::System.SR.UsingResourceKeys() ? "Arg_ArgumentOutOfRangeException" : "Specified argument was out of the range of valid values.";
        internal static string Arg_ArrayZeroError => global::System.SR.UsingResourceKeys() ? "Arg_ArrayZeroError" : "Array must not be of length zero.";
        internal static string Arg_HexBinaryStylesNotSupported => global::System.SR.UsingResourceKeys() ? "Arg_HexBinaryStylesNotSupported" : "The number styles AllowHexSpecifier and AllowBinarySpecifier are not supported on the decimal type.";
        internal static string Arg_InvalidHexBinaryStyle => global::System.SR.UsingResourceKeys() ? "Arg_InvalidHexBinaryStyle" : "With the AllowHexSpecifier or AllowBinarySpecifier bit set in the enum bit field, the only other valid bits that can be combined into the enum value must be AllowLeadingWhite and AllowTrailingWhite.";
        internal static string Arg_BinaryStyleNotSupported => global::System.SR.UsingResourceKeys() ? "Arg_BinaryStyleNotSupported" : "The number style AllowBinarySpecifier is not supported on floating point data types.";
        internal static string Arg_InvalidHexFloatStyle => global::System.SR.UsingResourceKeys() ? "Arg_InvalidHexFloatStyle" : "With the AllowHexSpecifier bit set in the enum bit field, the only other valid bits that can be combined into the enum value must be a subset of HexFloat (AllowLeadingWhite, AllowTrailingWhite, AllowLeadingSign, AllowDecimalPoint, and AllowExponent). AllowExponent is required when AllowHexSpecifier is specified.";
        internal static string ArgumentNull_ArrayValue => global::System.SR.UsingResourceKeys() ? "ArgumentNull_ArrayValue" : "Found a null value within an array.";
        internal static string ArgumentOutOfRange_Count => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Count" : "Count must be positive and count must refer to a location within the string/array/collection.";
        internal static string ArgumentOutOfRange_GetByteCountOverflow => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_GetByteCountOverflow" : "Too many characters. The resulting number of bytes is larger than what can be returned as an int.";

        internal static string ArgumentOutOfRange_IndexMustBeLess => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string ArgumentOutOfRange_OffsetLength => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_OffsetLength" : "Offset and length must refer to a position in the string.";

        internal static string Argument_CompareOptionOrdinal => global::System.SR.UsingResourceKeys() ? "Argument_CompareOptionOrdinal" : "CompareOption.Ordinal cannot be used with other options.";
        internal static string Argument_ConflictingDateTimeRoundtripStyles => global::System.SR.UsingResourceKeys() ? "Argument_ConflictingDateTimeRoundtripStyles" : "The DateTimeStyles value RoundtripKind cannot be used with the values AssumeLocal, AssumeUniversal or AdjustToUniversal.";
        internal static string Argument_ConflictingDateTimeStyles => global::System.SR.UsingResourceKeys() ? "Argument_ConflictingDateTimeStyles" : "The DateTimeStyles values AssumeLocal and AssumeUniversal cannot be used together.";
        internal static string Argument_CultureIetfNotSupported => global::System.SR.UsingResourceKeys() ? "Argument_CultureIetfNotSupported" : "Culture IETF Name {0} is not a recognized IETF name.";
        internal static string Argument_CultureIsNeutral => global::System.SR.UsingResourceKeys() ? "Argument_CultureIsNeutral" : "Culture ID {0} (0x{0:X4}) is a neutral culture; a region cannot be created from it.";
        internal static string Argument_CultureNotSupported => global::System.SR.UsingResourceKeys() ? "Argument_CultureNotSupported" : "Culture is not supported.";
        internal static string Argument_CultureNotSupportedInInvariantMode => global::System.SR.UsingResourceKeys() ? "Argument_CultureNotSupportedInInvariantMode" : "Only the invariant culture is supported in globalization-invariant mode. See https://aka.ms/GlobalizationInvariantMode for more information.";
        internal static string Argument_CustomCultureCannotBePassedByNumber => global::System.SR.UsingResourceKeys() ? "Argument_CustomCultureCannotBePassedByNumber" : "Customized cultures cannot be passed by LCID, only by name.";
        internal static string Argument_InvalidArrayLength => global::System.SR.UsingResourceKeys() ? "Argument_InvalidArrayLength" : "Length of the array must be {0}.";
        internal static string Argument_InvalidCalendar => global::System.SR.UsingResourceKeys() ? "Argument_InvalidCalendar" : "Not a valid calendar for the given culture.";
        internal static string Argument_InvalidCultureName => global::System.SR.UsingResourceKeys() ? "Argument_InvalidCultureName" : "Culture name '{0}' is not supported.";
        internal static string Argument_InvalidDateTimeStyles => global::System.SR.UsingResourceKeys() ? "Argument_InvalidDateTimeStyles" : "An undefined DateTimeStyles value is being used.";
        internal static string Argument_InvalidDigitSubstitution => global::System.SR.UsingResourceKeys() ? "Argument_InvalidDigitSubstitution" : "The DigitSubstitution property must be of a valid member of the DigitShapes enumeration. Valid entries include Context, NativeNational or None.";
        internal static string Argument_InvalidFlag => global::System.SR.UsingResourceKeys() ? "Argument_InvalidFlag" : "Value of flags is invalid.";
        internal static string Argument_InvalidGroupSize => global::System.SR.UsingResourceKeys() ? "Argument_InvalidGroupSize" : "Every element in the value array should be between one and nine, except for the last element, which can be zero.";
        internal static string Argument_InvalidNormalizationForm => global::System.SR.UsingResourceKeys() ? "Argument_InvalidNormalizationForm" : "Invalid or unsupported normalization form.";
        internal static string Argument_InvalidNativeDigitCount => global::System.SR.UsingResourceKeys() ? "Argument_InvalidNativeDigitCount" : "The NativeDigits array must contain exactly ten members.";
        internal static string Argument_InvalidNativeDigitValue => global::System.SR.UsingResourceKeys() ? "Argument_InvalidNativeDigitValue" : "Each member of the NativeDigits array must be a single text element (one or more UTF-16 code points) with a Unicode Nd (Number, Decimal Digit) property indicating it is a digit.";
        internal static string Argument_InvalidNumberStyles => global::System.SR.UsingResourceKeys() ? "Argument_InvalidNumberStyles" : "An undefined NumberStyles value is being used.";
        internal static string Argument_InvalidNeutralRegionName => global::System.SR.UsingResourceKeys() ? "Argument_InvalidNeutralRegionName" : "The region name {0} should not correspond to neutral culture; a specific culture name is required.";
        internal static string Argument_InvalidResourceCultureName => global::System.SR.UsingResourceKeys() ? "Argument_InvalidResourceCultureName" : "The given culture name '{0}' cannot be used to locate a resource file. Resource filenames must consist of only letters, numbers, hyphens or underscores.";
        internal static string Argument_NoRegionInvariantCulture => global::System.SR.UsingResourceKeys() ? "Argument_NoRegionInvariantCulture" : "There is no region associated with the Invariant Culture (Culture ID: 0x7F).";
        internal static string Argument_OneOfCulturesNotSupported => global::System.SR.UsingResourceKeys() ? "Argument_OneOfCulturesNotSupported" : "Culture name {0} or {1} is not supported.";
        internal static string Argument_OnlyMscorlib => global::System.SR.UsingResourceKeys() ? "Argument_OnlyMscorlib" : "Only mscorlib's assembly is valid.";

        internal static string Argument_UnsupportedNormalizationFormInBrowser => global::System.SR.UsingResourceKeys() ? "Argument_UnsupportedNormalizationFormInBrowser" : "`NormalizationForm.FormKC` and `NormalizationForm.FormKD` are not supported in browser environments or WebAssembly.";

        internal static string Format_BadFormatSpecifier => global::System.SR.UsingResourceKeys() ? "Format_BadFormatSpecifier" : "Format specifier '{0}' was invalid.";
        internal static string Format_BadQuote => global::System.SR.UsingResourceKeys() ? "Format_BadQuote" : "Cannot find a matching quote character for the character '{0}'.";
        internal static string Format_BadTimeSpan => global::System.SR.UsingResourceKeys() ? "Format_BadTimeSpan" : "String '{0}' was not recognized as a valid TimeSpan.";
        internal static string Format_InvalidString => global::System.SR.UsingResourceKeys() ? "Format_InvalidString" : "Input string was not in a correct format.";
        internal static string Format_NoFormatSpecifier => global::System.SR.UsingResourceKeys() ? "Format_NoFormatSpecifier" : "No format specifiers were provided.";
        internal static string InvalidOperation_EnumOpCantHappen => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumOpCantHappen" : "Enumeration has either not started or has already finished.";
        internal static string ArgumentOutOfRange_AddValue => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_AddValue" : "Value to add was out of range.";
        internal static string ArgumentOutOfRange_BadHourMinuteSecond => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_BadHourMinuteSecond" : "Hour, Minute, and Second parameters describe an un-representable DateTime.";
        internal static string ArgumentOutOfRange_BadYearMonthDay => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_BadYearMonthDay" : "Year, Month, and Day parameters describe an un-representable DateTime.";
        internal static string ArgumentOutOfRange_Bounds_Lower_Upper => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Bounds_Lower_Upper" : "Argument must be between {0} and {1}.";
        internal static string ArgumentOutOfRange_CalendarRange => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_CalendarRange" : "Specified time is not supported in this calendar. It should be between {0} (Gregorian date) and {1} (Gregorian date), inclusive.";
        internal static string ArgumentOutOfRange_Day => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Day" : "Day must be between 1 and {0} for month {1}.";
        internal static string ArgumentOutOfRange_DayOfWeek => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_DayOfWeek" : "The DayOfWeek enumeration must be in the range 0 through 6.";
        internal static string ArgumentOutOfRange_Era => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Era" : "Time value was out of era range.";
        internal static string ArgumentOutOfRange_IndexCountBuffer => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexCountBuffer" : "Index and count must refer to a location within the buffer.";
        internal static string ArgumentOutOfRange_IndexMustBeLessOrEqual => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLessOrEqual" : "Index was out of range. Must be non-negative and less than or equal to the size of the collection.";
        internal static string ArgumentOutOfRange_InvalidEraValue => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_InvalidEraValue" : "Era value was not valid.";
        internal static string ArgumentOutOfRange_Month => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Month" : "Month must be between one and twelve.";
        internal static string ArgumentOutOfRange_NeedNonNegNum => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string ArgumentOutOfRange_Range => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Range" : "Valid values are between {0} and {1}, inclusive.";
        internal static string ArgumentOutOfRange_Week_ISO => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Week_ISO" : "The week parameter must be in the range 1 through 53.";
        internal static string ArgumentOutOfRange_Year => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Year" : "Year must be between 1 and 9999.";
        internal static string Argument_IdnBadBidi => global::System.SR.UsingResourceKeys() ? "Argument_IdnBadBidi" : "Left to right characters may not be mixed with right to left characters in IDN labels.";
        internal static string Argument_IdnBadLabelSize => global::System.SR.UsingResourceKeys() ? "Argument_IdnBadLabelSize" : "IDN labels must be between 1 and 63 characters long.";
        internal static string Argument_IdnBadNameSize => global::System.SR.UsingResourceKeys() ? "Argument_IdnBadNameSize" : "IDN names must be between 1 and {0} characters long.";
        internal static string Argument_IdnBadPunycode => global::System.SR.UsingResourceKeys() ? "Argument_IdnBadPunycode" : "Invalid IDN encoded string.";
        internal static string Argument_IdnBadStd3 => global::System.SR.UsingResourceKeys() ? "Argument_IdnBadStd3" : "Label contains character '{0}' not allowed with UseStd3AsciiRules";
        internal static string Argument_IdnIllegalName => global::System.SR.UsingResourceKeys() ? "Argument_IdnIllegalName" : "Decoded string is not a valid IDN name.";
        internal static string Argument_InvalidCharSequence => global::System.SR.UsingResourceKeys() ? "Argument_InvalidCharSequence" : "Invalid Unicode code point found at index {0}.";
        internal static string Argument_NoEra => global::System.SR.UsingResourceKeys() ? "Argument_NoEra" : "No Era was supplied.";
        internal static string Argument_ResultCalendarRange => global::System.SR.UsingResourceKeys() ? "Argument_ResultCalendarRange" : "The result is out of the supported range for this calendar. The result should be between {0} (Gregorian date) and {1} (Gregorian date), inclusive.";
        internal static string InvalidOperation_DateTimeParsing => global::System.SR.UsingResourceKeys() ? "InvalidOperation_DateTimeParsing" : "Internal Error in DateTime and Calendar operations.";
        internal static string InvalidOperation_ReadOnly => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ReadOnly" : "Instance is read-only.";
        internal static string Overflow_TimeSpanElementTooLarge => global::System.SR.UsingResourceKeys() ? "Overflow_TimeSpanElementTooLarge" : "The TimeSpan string '{0}' could not be parsed because at least one of the numeric components is out of range or contains too many digits.";

        // NetWasm strings for its globalization boundaries.

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);

        internal static string Format(IFormatProvider? provider, string format, params object?[] args) =>
            global::System.SR.Format(provider, format, args);
    }
}
