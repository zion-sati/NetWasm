// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Collections.NonGeneric uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Collections.NonGeneric's Strings.resx at that commit.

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

        internal static string Arg_RankMultiDimNotSupported => UsingResourceKeys() ? "Arg_RankMultiDimNotSupported" : "Only single dimensional arrays are supported for the requested action.";
        internal static string Arg_RemoveArgNotFound => UsingResourceKeys() ? "Arg_RemoveArgNotFound" : "Cannot remove the specified item because it was not found in the specified Collection.";
        internal static string Argument_InvalidOffLen => UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string ArgumentOutOfRange_IndexMustBeLess => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string ArgumentOutOfRange_IndexMustBeLessOrEqual => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLessOrEqual" : "Index was out of range. Must be non-negative and less than or equal to the size of the collection.";
        internal static string InvalidOperation_EmptyQueue => UsingResourceKeys() ? "InvalidOperation_EmptyQueue" : "Queue empty.";
        internal static string InvalidOperation_EmptyStack => UsingResourceKeys() ? "InvalidOperation_EmptyStack" : "Stack empty.";
        internal static string InvalidOperation_EnumEnded => UsingResourceKeys() ? "InvalidOperation_EnumEnded" : "Enumeration already finished.";
        internal static string InvalidOperation_EnumFailedVersion => UsingResourceKeys() ? "InvalidOperation_EnumFailedVersion" : "Collection was modified after the enumerator was instantiated.";
        internal static string InvalidOperation_EnumNotStarted => UsingResourceKeys() ? "InvalidOperation_EnumNotStarted" : "Enumeration has not started. Call MoveNext.";
    }
}
