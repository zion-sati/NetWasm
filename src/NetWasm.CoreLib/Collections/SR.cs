// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/runtime System.Collections.Immutable at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.

namespace System.Collections
{
    internal static class SR
    {
        internal static string Arg_ArrayPlusOffTooSmall => global::System.SR.UsingResourceKeys() ? "Arg_ArrayPlusOffTooSmall" : "Destination array is not long enough to copy all the items in the collection. Check array index and length.";
        internal static string Arg_ArrayLengthsDiffer => global::System.SR.UsingResourceKeys() ? "Arg_ArrayLengthsDiffer" : "Array lengths must be the same.";
        internal static string Arg_BitArrayTypeUnsupported => global::System.SR.UsingResourceKeys() ? "Arg_BitArrayTypeUnsupported" : "Only supported array types for CopyTo on BitArrays are Boolean[], Int32[] and Byte[].";
        internal static string Arg_BogusIComparer => global::System.SR.UsingResourceKeys() ? "Arg_BogusIComparer" : "Unable to sort because the IComparer.Compare() method returns inconsistent results. Either a value does not compare equal to itself, or one value repeatedly compared to another value yields different results. IComparer: '{0}'.";
        internal static string Arg_KeyNotFoundWithKey => global::System.SR.UsingResourceKeys() ? "Arg_KeyNotFoundWithKey" : "The given key '{0}' was not present in the dictionary.";
        internal static string Arg_NonZeroLowerBound => global::System.SR.UsingResourceKeys() ? "Arg_NonZeroLowerBound" : "The lower bound of target array must be zero.";
        internal static string Arg_RankMultiDimNotSupported => global::System.SR.UsingResourceKeys() ? "Arg_RankMultiDimNotSupported" : "Only single dimensional arrays are supported for the requested action.";
        internal static string Arg_WrongType => global::System.SR.UsingResourceKeys() ? "Arg_WrongType" : "The value '{0}' is not of type '{1}' and cannot be used in this generic collection.";
        internal static string Arg_HTCapacityOverflow => global::System.SR.UsingResourceKeys() ? "Arg_HTCapacityOverflow" : "Hashtable's capacity overflowed and went negative. Check load factor, capacity and the current size of the table.";
        internal static string Arg_CannotMixComparisonInfrastructure => global::System.SR.UsingResourceKeys() ? "Arg_CannotMixComparisonInfrastructure" : "The usage of IKeyComparer and IHashCodeProvider/IComparer interfaces cannot be mixed; use one or the other.";
        internal static string Argument_AddingDuplicate => global::System.SR.UsingResourceKeys() ? "Argument_AddingDuplicate" : "An item with the same key has already been added. Key: {0}";
        internal static string Argument_AddingDuplicate__ => global::System.SR.UsingResourceKeys() ? "Argument_AddingDuplicate__" : "Item has already been added. Key in dictionary: '{0}'  Key being added: '{1}'";
        internal static string Argument_ArrayTooLarge => global::System.SR.UsingResourceKeys() ? "Argument_ArrayTooLarge" : "The input array length must not exceed Int32.MaxValue / {0}. Otherwise BitArray.Length would exceed Int32.MaxValue.";
        internal static string Argument_IncompatibleArrayType => global::System.SR.UsingResourceKeys() ? "Argument_IncompatibleArrayType" : "Target array type is not compatible with the type of items in the collection.";
        internal static string Argument_InvalidArgumentForComparison => global::System.SR.UsingResourceKeys() ? "Argument_InvalidArgumentForComparison" : "Type of argument is not compatible with the generic comparer.";
        internal static string Argument_InvalidOffLen => global::System.SR.UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string Argument_ImplementIComparable => global::System.SR.UsingResourceKeys() ? "Argument_ImplementIComparable" : "At least one object must implement IComparable.";
        internal static string ArgumentOutOfRange_MustBeNonNegNum => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_MustBeNonNegNum" : "'{0}' must be non-negative.";
        internal static string ArgumentOutOfRange_BiggerThanCollection => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_BiggerThanCollection" : "Larger than collection size.";
        internal static string ArgumentOutOfRange_Count => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Count" : "Count must be positive and count must refer to a location within the string/array/collection.";
        internal static string ArgumentOutOfRange_IndexMustBeLess => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string ArgumentOutOfRange_IndexMustBeLessOrEqual => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLessOrEqual" : "Index was out of range. Must be non-negative and less than or equal to the size of the collection.";
        internal static string ArgumentOutOfRange_HashtableLoadFactor => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_HashtableLoadFactor" : "Load factor needs to be between 0.1 and 1.0.";
        internal static string ArgumentOutOfRange_ListInsert => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_ListInsert" : "Index must be within the bounds of the List.";
        internal static string ArgumentOutOfRange_NeedNonNegNum => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string ArgumentOutOfRange_SmallCapacity => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_SmallCapacity" : "capacity was less than the current size.";
        internal static string CapacityMustBeGreaterThanOrEqualToCount => global::System.SR.UsingResourceKeys() ? "CapacityMustBeGreaterThanOrEqualToCount" : "Capacity was less than the current Count of elements.";
        internal static string ConcurrentCollection_SyncRoot_NotSupported => global::System.SR.UsingResourceKeys() ? "ConcurrentCollection_SyncRoot_NotSupported" : "The SyncRoot property may not be used for the synchronization of concurrent collections.";
        internal static string ConcurrentDictionary_ArrayIncorrectType => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_ArrayIncorrectType" : "The array is multidimensional, or the type parameter for the set cannot be cast automatically to the type of the destination array.";
        internal static string ConcurrentDictionary_ArrayNotLargeEnough => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_ArrayNotLargeEnough" : "The index is equal to or greater than the length of the array, or the number of elements in the dictionary is greater than the available space from index to the end of the destination array.";
        internal static string ConcurrentDictionary_ConcurrencyLevelMustBePositiveOrNegativeOne => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_ConcurrencyLevelMustBePositiveOrNegativeOne" : "The concurrencyLevel argument must be positive, or -1 to indicate a default level.";
        internal static string ConcurrentDictionary_KeyAlreadyExisted => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_KeyAlreadyExisted" : "The key already existed in the dictionary.";
        internal static string ConcurrentDictionary_SourceContainsDuplicateKeys => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_SourceContainsDuplicateKeys" : "The source argument contains duplicate keys.";
        internal static string ConcurrentDictionary_TypeOfKeyIncorrect => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_TypeOfKeyIncorrect" : "The key was of an incorrect type for this dictionary.";
        internal static string ConcurrentDictionary_TypeOfValueIncorrect => global::System.SR.UsingResourceKeys() ? "ConcurrentDictionary_TypeOfValueIncorrect" : "The value was of an incorrect type for this dictionary.";
        internal static string InvalidOperation_IncompatibleComparer => global::System.SR.UsingResourceKeys() ? "InvalidOperation_IncompatibleComparer" : "The collection, in conjunction with its comparer, does not support the specified alternate key type.";
        internal static string InvalidOperation_ConcurrentOperationsNotSupported => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ConcurrentOperationsNotSupported" : "Concurrent operations are not supported.";
        internal static string InvalidOperation_IComparerFailed => global::System.SR.UsingResourceKeys() ? "InvalidOperation_IComparerFailed" : "Failed to compare two elements in the array.";
        internal static string InvalidOperation_HashInsertFailed => global::System.SR.UsingResourceKeys() ? "InvalidOperation_HashInsertFailed" : "Hashtable insert failed. Load factor too high. The most common cause is multiple threads writing to the Hashtable simultaneously.";
        internal static string InvalidOperation_EmptyQueue => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EmptyQueue" : "Queue empty.";
        internal static string InvalidOperation_EnumFailedVersion => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumFailedVersion" : "Collection was modified after the enumerator was instantiated.";
        internal static string InvalidOperation_EnumEnded => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumEnded" : "Enumeration already finished.";
        internal static string InvalidOperation_EnumNotStarted => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumNotStarted" : "Enumeration has not started. Call MoveNext.";
        internal static string InvalidOperation_UnderlyingArrayListChanged => global::System.SR.UsingResourceKeys() ? "InvalidOperation_UnderlyingArrayListChanged" : "This range in the underlying list is invalid. A possible cause is that elements were removed.";
        internal static string InvalidOperation_EnumOpCantHappen => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumOpCantHappen" : "Enumeration has either not started or has already finished.";
        internal static string NotSupported_KeyCollectionSet => global::System.SR.UsingResourceKeys() ? "NotSupported_KeyCollectionSet" : "Mutating a key collection derived from a dictionary is not allowed.";
        internal static string NotSupported_FixedSizeCollection => global::System.SR.UsingResourceKeys() ? "NotSupported_FixedSizeCollection" : "Collection was of a fixed size.";
        internal static string NotSupported_RangeCollection => global::System.SR.UsingResourceKeys() ? "NotSupported_RangeCollection" : "The specified operation is not supported on Ranges.";
        internal static string NotSupported_ReadOnlyCollection => global::System.SR.UsingResourceKeys() ? "NotSupported_ReadOnlyCollection" : "Collection is read-only.";
        internal static string NotSupported_ValueCollectionSet => global::System.SR.UsingResourceKeys() ? "NotSupported_ValueCollectionSet" : "Mutating a value collection derived from a dictionary is not allowed.";
        internal static string Arg_KeyNotFound => global::System.SR.UsingResourceKeys() ? "Arg_KeyNotFound" : "The given key was not present in the dictionary.";

        // Under System.Resources.UseSystemResourceKeys, the key and its arguments, as upstream's SR.Format writes them.
        internal static string Format(string format, object? value) =>
            global::System.SR.UsingResourceKeys() ? string.Join(", ", format, value) :
            format.Replace("{0}", value?.ToString() ?? string.Empty);

        internal static string Format(string format, object? first, object? second) =>
            global::System.SR.UsingResourceKeys() ? string.Join(", ", format, first, second) :
            format.Replace("{0}", first?.ToString() ?? string.Empty)
                .Replace("{1}", second?.ToString() ?? string.Empty);
    }
}
