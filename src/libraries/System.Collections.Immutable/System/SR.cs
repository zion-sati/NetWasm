// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Collections.Immutable uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Collections.Immutable's Strings.resx at that commit.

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

        internal static string Arg_ArrayPlusOffTooSmall => UsingResourceKeys() ? "Arg_ArrayPlusOffTooSmall" : "Destination array is not long enough to copy all the items in the collection. Check array index and length.";
        internal static string Arg_NonZeroLowerBound => UsingResourceKeys() ? "Arg_NonZeroLowerBound" : "The lower bound of target array must be zero.";
        internal static string Arg_RankMultiDimNotSupported => UsingResourceKeys() ? "Arg_RankMultiDimNotSupported" : "Only single dimensional arrays are supported for the requested action.";
        internal static string ArgumentOutOfRange_NeedNonNegNum => UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string Argument_IncompatibleArrayType => UsingResourceKeys() ? "Argument_IncompatibleArrayType" : "Target array type is not compatible with the type of items in the collection.";
        internal static string InvalidOperationOnDefaultArray => UsingResourceKeys() ? "InvalidOperationOnDefaultArray" : "This operation cannot be performed on a default instance of ImmutableArray<T>.  Consider initializing the array, or checking the ImmutableArray<T>.IsDefault property.";
        internal static string CapacityMustBeGreaterThanOrEqualToCount => UsingResourceKeys() ? "CapacityMustBeGreaterThanOrEqualToCount" : "Capacity was less than the current Count of elements.";
        internal static string CapacityMustEqualCountOnMove => UsingResourceKeys() ? "CapacityMustEqualCountOnMove" : "MoveToImmutable can only be performed when Count equals Capacity.";
        internal static string ArrayInitializedStateNotEqual => UsingResourceKeys() ? "ArrayInitializedStateNotEqual" : "Object is not an array with the same initialization state as the array to compare it to.";
        internal static string ArrayLengthsNotEqual => UsingResourceKeys() ? "ArrayLengthsNotEqual" : "Object is not an array with the same number of elements as the array to compare it to.";
        internal static string CannotFindOldValue => UsingResourceKeys() ? "CannotFindOldValue" : "Cannot find the old value";
        internal static string CollectionModifiedDuringEnumeration => UsingResourceKeys() ? "CollectionModifiedDuringEnumeration" : "Collection was modified; enumeration operation may not execute.";
        internal static string DuplicateKey => UsingResourceKeys() ? "DuplicateKey" : "An element with the same key but a different value already exists. Key: '{0}'";
        internal static string InvalidEmptyOperation => UsingResourceKeys() ? "InvalidEmptyOperation" : "This operation does not apply to an empty instance.";
        internal static string Arg_KeyNotFoundWithKey => UsingResourceKeys() ? "Arg_KeyNotFoundWithKey" : "The given key '{0}' was not present in the dictionary.";
        internal static string InvalidOperation_IncompatibleComparer => UsingResourceKeys() ? "InvalidOperation_IncompatibleComparer" : "The collection, in conjunction with its comparer, does not support the specified alternate key type.";
        internal static string Arg_HTCapacityOverflow => UsingResourceKeys() ? "Arg_HTCapacityOverflow" : "Hashtable's capacity overflowed and went negative. Check load factor, capacity and the current size of the table.";
    }
}
