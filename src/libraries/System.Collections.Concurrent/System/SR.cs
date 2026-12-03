// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Collections.Concurrent uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Collections.Concurrent's Strings.resx at that commit.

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

        internal static string BlockingCollection_Add_ConcurrentCompleteAdd => UsingResourceKeys() ? "BlockingCollection_Add_ConcurrentCompleteAdd" : "CompleteAdding may not be used concurrently with additions to the collection.";
        internal static string BlockingCollection_Add_Failed => UsingResourceKeys() ? "BlockingCollection_Add_Failed" : "The underlying collection didn't accept the item.";
        internal static string BlockingCollection_CantAddAnyWhenCompleted => UsingResourceKeys() ? "BlockingCollection_CantAddAnyWhenCompleted" : "At least one of the specified collections is marked as complete with regards to additions.";
        internal static string BlockingCollection_CantTakeAnyWhenAllDone => UsingResourceKeys() ? "BlockingCollection_CantTakeAnyWhenAllDone" : "All collections are marked as complete with regards to additions.";
        internal static string BlockingCollection_CantTakeWhenDone => UsingResourceKeys() ? "BlockingCollection_CantTakeWhenDone" : "The collection argument is empty and has been marked as complete with regards to additions.";
        internal static string BlockingCollection_Completed => UsingResourceKeys() ? "BlockingCollection_Completed" : "The collection has been marked as complete with regards to additions.";
        internal static string BlockingCollection_CopyTo_IncorrectType => UsingResourceKeys() ? "BlockingCollection_CopyTo_IncorrectType" : "The array argument is of the incorrect type.";
        internal static string BlockingCollection_CopyTo_MultiDim => UsingResourceKeys() ? "BlockingCollection_CopyTo_MultiDim" : "The array argument is multidimensional.";
        internal static string BlockingCollection_CopyTo_NonNegative => UsingResourceKeys() ? "BlockingCollection_CopyTo_NonNegative" : "The index argument must be greater than or equal zero.";
        internal static string BlockingCollection_Take_CollectionModified => UsingResourceKeys() ? "BlockingCollection_Take_CollectionModified" : "The underlying collection was modified from outside of the BlockingCollection<T>.";
        internal static string BlockingCollection_TimeoutInvalid => UsingResourceKeys() ? "BlockingCollection_TimeoutInvalid" : "The specified timeout must represent a value between -1 and {0}, inclusive.";
        internal static string BlockingCollection_ValidateCollectionsArray_DispElems => UsingResourceKeys() ? "BlockingCollection_ValidateCollectionsArray_DispElems" : "The collections argument contains at least one disposed element.";
        internal static string BlockingCollection_ValidateCollectionsArray_LargeSize => UsingResourceKeys() ? "BlockingCollection_ValidateCollectionsArray_LargeSize" : "The collections length is greater than the supported range.";
        internal static string BlockingCollection_ValidateCollectionsArray_NullElems => UsingResourceKeys() ? "BlockingCollection_ValidateCollectionsArray_NullElems" : "The collections argument contains at least one null element.";
        internal static string BlockingCollection_ValidateCollectionsArray_ZeroSize => UsingResourceKeys() ? "BlockingCollection_ValidateCollectionsArray_ZeroSize" : "The collections argument is a zero-length array.";
        internal static string BlockingCollection_ctor_CountMoreThanCapacity => UsingResourceKeys() ? "BlockingCollection_ctor_CountMoreThanCapacity" : "The collection argument contains more items than are allowed by the boundedCapacity.";
        internal static string Collection_CopyTo_TooManyElems => UsingResourceKeys() ? "Collection_CopyTo_TooManyElems" : "The number of elements in the collection is greater than the available space from index to the end of the destination array.";
        internal static string ConcurrentCollection_SyncRoot_NotSupported => UsingResourceKeys() ? "ConcurrentCollection_SyncRoot_NotSupported" : "The SyncRoot property may not be used for the synchronization of concurrent collections.";
        internal static string ConcurrentStack_PushPopRange_InvalidCount => UsingResourceKeys() ? "ConcurrentStack_PushPopRange_InvalidCount" : "The sum of the startIndex and count arguments must be less than or equal to the collection's Count.";
        internal static string Partitioner_DynamicPartitionsNotSupported => UsingResourceKeys() ? "Partitioner_DynamicPartitionsNotSupported" : "Dynamic partitions are not supported by this partitioner.";
        internal static string PartitionerStatic_CurrentCalledBeforeMoveNext => UsingResourceKeys() ? "PartitionerStatic_CurrentCalledBeforeMoveNext" : "MoveNext must be called at least once before calling Current.";
    }
}
