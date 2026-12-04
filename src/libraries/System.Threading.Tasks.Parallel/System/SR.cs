// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Threading.Tasks.Parallel uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Threading.Tasks.Parallel's Strings.resx at that commit.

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

        internal static string ParallelState_Break_InvalidOperationException_BreakAfterStop => UsingResourceKeys() ? "ParallelState_Break_InvalidOperationException_BreakAfterStop" : "Break was called after Stop was called.";
        internal static string ParallelState_NotSupportedException_UnsupportedMethod => UsingResourceKeys() ? "ParallelState_NotSupportedException_UnsupportedMethod" : "This method is not supported.";
        internal static string ParallelState_Stop_InvalidOperationException_StopAfterBreak => UsingResourceKeys() ? "ParallelState_Stop_InvalidOperationException_StopAfterBreak" : "Stop was called after Break was called.";
        internal static string Parallel_ForEach_NullEnumerator => UsingResourceKeys() ? "Parallel_ForEach_NullEnumerator" : "The source returned a null enumerator.";
        internal static string Parallel_ForEach_OrderedPartitionerKeysNotNormalized => UsingResourceKeys() ? "Parallel_ForEach_OrderedPartitionerKeysNotNormalized" : "This method requires the use of an OrderedPartitioner with the KeysNormalized property set to true.";
        internal static string Parallel_ForEach_PartitionerNotDynamic => UsingResourceKeys() ? "Parallel_ForEach_PartitionerNotDynamic" : "The Partitioner must support dynamic partitioning.";
        internal static string Parallel_ForEach_PartitionerReturnedNull => UsingResourceKeys() ? "Parallel_ForEach_PartitionerReturnedNull" : "The Partitioner returned a null partitioner source.";
        internal static string Parallel_Invoke_ActionNull => UsingResourceKeys() ? "Parallel_Invoke_ActionNull" : "One of the actions was null.";
    }
}
