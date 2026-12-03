// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Linq.Parallel uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Linq.Parallel's Strings.resx at that commit.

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

        internal static string Arg_HTCapacityOverflow => UsingResourceKeys() ? "Arg_HTCapacityOverflow" : "Hashtable's capacity overflowed and went negative. Check load factor, capacity and the current size of the table.";
        internal static string MoreThanOneMatch => UsingResourceKeys() ? "MoreThanOneMatch" : "Sequence contains more than one matching element";
        internal static string NoElements => UsingResourceKeys() ? "NoElements" : "Sequence contains no elements";
        internal static string PLINQ_CommonEnumerator_Current_NotStarted => UsingResourceKeys() ? "PLINQ_CommonEnumerator_Current_NotStarted" : "Enumeration has not started. MoveNext must be called to initiate enumeration.";
        internal static string PLINQ_DisposeRequested => UsingResourceKeys() ? "PLINQ_DisposeRequested" : "The query enumerator has been disposed.";
        internal static string PLINQ_EnumerationPreviouslyFailed => UsingResourceKeys() ? "PLINQ_EnumerationPreviouslyFailed" : "The query enumerator previously threw an exception.";
        internal static string PLINQ_ExternalCancellationRequested => UsingResourceKeys() ? "PLINQ_ExternalCancellationRequested" : "The query has been canceled via the token supplied to WithCancellation.";
        internal static string ParallelEnumerable_BinaryOpMustUseAsParallel => UsingResourceKeys() ? "ParallelEnumerable_BinaryOpMustUseAsParallel" : "The second data source of a binary operator must be of type System.Linq.ParallelQuery<T> rather than System.Collections.Generic.IEnumerable<T>. To fix this problem, use the AsParallel() extension method to convert the right data source to System.Linq.ParallelQuery<T>.";
        internal static string ParallelEnumerable_WithMergeOptions_InvalidOptions => UsingResourceKeys() ? "ParallelEnumerable_WithMergeOptions_InvalidOptions" : "The mergeOptions argument contains an invalid value.";
        internal static string ParallelEnumerable_WithQueryExecutionMode_InvalidMode => UsingResourceKeys() ? "ParallelEnumerable_WithQueryExecutionMode_InvalidMode" : "The executionMode argument contains an invalid value.";
        internal static string ParallelPartitionable_IncorretElementCount => UsingResourceKeys() ? "ParallelPartitionable_IncorretElementCount" : "The returned array's length must equal the number of partitions requested.";
        internal static string ParallelPartitionable_NullElement => UsingResourceKeys() ? "ParallelPartitionable_NullElement" : "Elements returned must not be null.";
        internal static string ParallelPartitionable_NullReturn => UsingResourceKeys() ? "ParallelPartitionable_NullReturn" : "The return value must not be null.";
        internal static string ParallelQuery_DuplicateDOP => UsingResourceKeys() ? "ParallelQuery_DuplicateDOP" : "The WithDegreeOfParallelism operator may be used at most once in a query.";
        internal static string ParallelQuery_DuplicateExecutionMode => UsingResourceKeys() ? "ParallelQuery_DuplicateExecutionMode" : "The WithExecutionMode operator may be used at most once in a query.";
        internal static string ParallelQuery_DuplicateMergeOptions => UsingResourceKeys() ? "ParallelQuery_DuplicateMergeOptions" : "The WithMergeOptions operator may be used at most once in a query.";
        internal static string ParallelQuery_DuplicateTaskScheduler => UsingResourceKeys() ? "ParallelQuery_DuplicateTaskScheduler" : "The WithTaskScheduler operator may be used at most once in a query.";
        internal static string ParallelQuery_DuplicateWithCancellation => UsingResourceKeys() ? "ParallelQuery_DuplicateWithCancellation" : "The WithCancellation operator may by used at most once in a query.";
        internal static string ParallelQuery_InvalidAsOrderedCall => UsingResourceKeys() ? "ParallelQuery_InvalidAsOrderedCall" : "AsOrdered may only be called on the result of AsParallel, ParallelEnumerable.Range, or ParallelEnumerable.Repeat.";
        internal static string ParallelQuery_InvalidNonGenericAsOrderedCall => UsingResourceKeys() ? "ParallelQuery_InvalidNonGenericAsOrderedCall" : "Non-generic AsOrdered may only be called on the result of the non-generic AsParallel.";
        internal static string ParallelQuery_PartitionerNotOrderable => UsingResourceKeys() ? "ParallelQuery_PartitionerNotOrderable" : "AsOrdered may not be used with a partitioner that is not orderable.";
        internal static string PartitionerQueryOperator_NullPartition => UsingResourceKeys() ? "PartitionerQueryOperator_NullPartition" : "Partitioner returned a null partition.";
        internal static string PartitionerQueryOperator_NullPartitionList => UsingResourceKeys() ? "PartitionerQueryOperator_NullPartitionList" : "Partitioner returned null instead of a list of partitions.";
        internal static string PartitionerQueryOperator_WrongNumberOfPartitions => UsingResourceKeys() ? "PartitionerQueryOperator_WrongNumberOfPartitions" : "Partitioner returned a wrong number of partitions.";
    }
}
