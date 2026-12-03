// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Collections uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Collections's Strings.resx at that commit.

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

        internal static string Arg_InsufficientSpace => UsingResourceKeys() ? "Arg_InsufficientSpace" : "Insufficient space in the target location to copy the information.";
        internal static string Arg_NonZeroLowerBound => UsingResourceKeys() ? "Arg_NonZeroLowerBound" : "The lower bound of target array must be zero.";
        internal static string Arg_RankMultiDimNotSupported => UsingResourceKeys() ? "Arg_RankMultiDimNotSupported" : "Only single dimensional arrays are supported for the requested action.";
        internal static string ArgumentOutOfRange_BiggerThanCollection => UsingResourceKeys() ? "ArgumentOutOfRange_BiggerThanCollection" : "Must be less than or equal to the size of the collection.";
        internal static string Argument_IncompatibleArrayType => UsingResourceKeys() ? "Argument_IncompatibleArrayType" : "Target array type is not compatible with the type of items in the collection.";
        internal static string ExternalLinkedListNode => UsingResourceKeys() ? "ExternalLinkedListNode" : "The LinkedList node does not belong to current LinkedList.";
        internal static string InvalidOperation_EnumFailedVersion => UsingResourceKeys() ? "InvalidOperation_EnumFailedVersion" : "Collection was modified after the enumerator was instantiated.";
        internal static string InvalidOperation_EnumOpCantHappen => UsingResourceKeys() ? "InvalidOperation_EnumOpCantHappen" : "Enumeration has either not started or has already finished.";
        internal static string LinkedListEmpty => UsingResourceKeys() ? "LinkedListEmpty" : "The LinkedList is empty.";
        internal static string LinkedListNodeIsAttached => UsingResourceKeys() ? "LinkedListNodeIsAttached" : "The LinkedList node already belongs to a LinkedList.";
        internal static string Serialization_MissingValues => UsingResourceKeys() ? "Serialization_MissingValues" : "The values for this dictionary are missing.";
        internal static string Arg_ArrayPlusOffTooSmall => UsingResourceKeys() ? "Arg_ArrayPlusOffTooSmall" : "Destination array is not long enough to copy all the items in the collection. Check array index and length.";
        internal static string Arg_WrongType => UsingResourceKeys() ? "Arg_WrongType" : "The value '{0}' is not of type '{1}' and cannot be used in this generic collection.";
        internal static string ArgumentOutOfRange_IndexMustBeLessOrEqual => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLessOrEqual" : "Index was out of range. Must be non-negative and less than or equal to the size of the collection.";
        internal static string Argument_InvalidOffLen => UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string InvalidOperation_EmptyQueue => UsingResourceKeys() ? "InvalidOperation_EmptyQueue" : "Queue empty.";
        internal static string Arg_KeyNotFoundWithKey => UsingResourceKeys() ? "Arg_KeyNotFoundWithKey" : "The given key '{0}' was not present in the dictionary.";
        internal static string Argument_AddingDuplicate => UsingResourceKeys() ? "Argument_AddingDuplicate" : "An item with the same key has already been added. Key: {0}";
        internal static string NotSupported_KeyCollectionSet => UsingResourceKeys() ? "NotSupported_KeyCollectionSet" : "Mutating a key collection derived from a dictionary is not allowed.";
        internal static string NotSupported_ValueCollectionSet => UsingResourceKeys() ? "NotSupported_ValueCollectionSet" : "Mutating a value collection derived from a dictionary is not allowed.";
        internal static string ArgumentOutOfRange_IndexMustBeLess => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string ArgumentOutOfRange_SmallCapacity => UsingResourceKeys() ? "ArgumentOutOfRange_SmallCapacity" : "capacity was less than the current size.";
        internal static string NotSupported_SortedListNestedWrite => UsingResourceKeys() ? "NotSupported_SortedListNestedWrite" : "This operation is not supported on SortedList nested types because they require modifying the original SortedList.";
        internal static string Serialization_InvalidOnDeser => UsingResourceKeys() ? "Serialization_InvalidOnDeser" : "OnDeserialization method was called while the object was not being deserialized.";
        internal static string Serialization_MismatchedCount => UsingResourceKeys() ? "Serialization_MismatchedCount" : "The serialized Count information doesn't match the number of items.";
        internal static string SortedSet_LowerValueGreaterThanUpperValue => UsingResourceKeys() ? "SortedSet_LowerValueGreaterThanUpperValue" : "Must be less than or equal to upperValue.";
        internal static string InvalidOperation_EmptyStack => UsingResourceKeys() ? "InvalidOperation_EmptyStack" : "Stack empty.";
        internal static string InvalidOperation_ConcurrentOperationsNotSupported => UsingResourceKeys() ? "InvalidOperation_ConcurrentOperationsNotSupported" : "Operations that change non-concurrent collections must have exclusive access. A concurrent update was performed on this collection and corrupted its state. The collection's state is no longer correct.";
        internal static string Arg_HTCapacityOverflow => UsingResourceKeys() ? "Arg_HTCapacityOverflow" : "Hashtable's capacity overflowed and went negative. Check load factor, capacity and the current size of the table.";
    }
}
