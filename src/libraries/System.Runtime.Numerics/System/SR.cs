// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Runtime.Numerics uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Runtime.Numerics's Strings.resx at that commit.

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

        internal static string Argument_InvalidHexBinaryStyle => UsingResourceKeys() ? "Argument_InvalidHexBinaryStyle" : "With the AllowHexSpecifier or AllowBinarySpecifier bit set in the enum bit field, the only other valid bits that can be combined into the enum value must be AllowLeadingWhite and AllowTrailingWhite.";
        internal static string Argument_InvalidNumberStyles => UsingResourceKeys() ? "Argument_InvalidNumberStyles" : "An undefined NumberStyles value is being used.";
        internal static string Format_TooLarge => UsingResourceKeys() ? "Format_TooLarge" : "The value is too large to be represented by this format specifier.";
        internal static string Overflow_ParseBigInteger => UsingResourceKeys() ? "Overflow_ParseBigInteger" : "The value could not be parsed.";
        internal static string Argument_MinMaxValue => UsingResourceKeys() ? "Argument_MinMaxValue" : "'{0}' cannot be greater than {1}.";
        internal static string Argument_MustBeBigInt => UsingResourceKeys() ? "Argument_MustBeBigInt" : "The parameter must be a BigInteger.";
        internal static string Overflow_BigIntInfinity => UsingResourceKeys() ? "Overflow_BigIntInfinity" : "BigInteger cannot represent infinity.";
        internal static string Overflow_Int128 => UsingResourceKeys() ? "Overflow_Int128" : "Value was either too large or too small for an Int128.";
        internal static string Overflow_Int32 => UsingResourceKeys() ? "Overflow_Int32" : "Value was either too large or too small for an Int32.";
        internal static string Overflow_Int64 => UsingResourceKeys() ? "Overflow_Int64" : "Value was either too large or too small for an Int64.";
        internal static string Overflow_Negative_Unsigned => UsingResourceKeys() ? "Overflow_Negative_Unsigned" : "Negative values do not have an unsigned representation.";
        internal static string Overflow_NotANumber => UsingResourceKeys() ? "Overflow_NotANumber" : "The value is not a number.";
        internal static string Overflow_UInt128 => UsingResourceKeys() ? "Overflow_UInt128" : "Value was either too large or too small for a UInt128.";
        internal static string Overflow_UInt32 => UsingResourceKeys() ? "Overflow_UInt32" : "Value was either too large or too small for a UInt32.";
        internal static string Overflow_UInt64 => UsingResourceKeys() ? "Overflow_UInt64" : "Value was either too large or too small for a UInt64.";
        internal static string ArgumentOutOfRange_NeedNonNegNum => UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string Argument_BadFormatSpecifier => UsingResourceKeys() ? "Argument_BadFormatSpecifier" : "Format specifier was invalid.";
        internal static string Arg_HexStyleNotSupported => UsingResourceKeys() ? "Arg_HexStyleNotSupported" : "The number style AllowHexSpecifier is not supported on floating point data types.";
    }
}
