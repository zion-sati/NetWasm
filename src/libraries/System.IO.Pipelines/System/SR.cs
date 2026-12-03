// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.IO.Pipelines uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.IO.Pipelines's Strings.resx at that commit.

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

        internal static string AdvanceToInvalidCursor => UsingResourceKeys() ? "AdvanceToInvalidCursor" : "The PipeReader has already advanced past the provided position.";
        internal static string ArgumentOutOfRange_NeedPosNum => UsingResourceKeys() ? "ArgumentOutOfRange_NeedPosNum" : "Positive number required.";
        internal static string ConcurrentOperationsNotSupported => UsingResourceKeys() ? "ConcurrentOperationsNotSupported" : "Concurrent reads or writes are not supported.";
        internal static string FlushCanceledOnPipeWriter => UsingResourceKeys() ? "FlushCanceledOnPipeWriter" : "Flush was canceled on underlying PipeWriter.";
        internal static string GetResultBeforeCompleted => UsingResourceKeys() ? "GetResultBeforeCompleted" : "Can't GetResult unless awaiter is completed.";
        internal static string InvalidExaminedOrConsumedPosition => UsingResourceKeys() ? "InvalidExaminedOrConsumedPosition" : "The examined position must be greater than or equal to the consumed position.";
        internal static string InvalidExaminedPosition => UsingResourceKeys() ? "InvalidExaminedPosition" : "The examined position cannot be less than the previously examined position.";
        internal static string InvalidZeroByteRead => UsingResourceKeys() ? "InvalidZeroByteRead" : "The PipeReader returned 0 bytes when the ReadResult was not completed or canceled.";
        internal static string ObjectDisposed_StreamClosed => UsingResourceKeys() ? "ObjectDisposed_StreamClosed" : "Cannot access a closed stream.";
        internal static string NoReadingOperationToComplete => UsingResourceKeys() ? "NoReadingOperationToComplete" : "No reading operation to complete.";
        internal static string NotSupported_UnreadableStream => UsingResourceKeys() ? "NotSupported_UnreadableStream" : "Stream does not support reading.";
        internal static string NotSupported_UnwritableStream => UsingResourceKeys() ? "NotSupported_UnwritableStream" : "Stream does not support writing.";
        internal static string ReadCanceledOnPipeReader => UsingResourceKeys() ? "ReadCanceledOnPipeReader" : "Read was canceled on underlying PipeReader.";
        internal static string ReaderAndWriterHasToBeCompleted => UsingResourceKeys() ? "ReaderAndWriterHasToBeCompleted" : "Both reader and writer has to be completed to be able to reset the pipe.";
        internal static string ReadingAfterCompleted => UsingResourceKeys() ? "ReadingAfterCompleted" : "Reading is not allowed after reader was completed.";
        internal static string ReadingIsInProgress => UsingResourceKeys() ? "ReadingIsInProgress" : "Reading is already in progress.";
        internal static string WritingAfterCompleted => UsingResourceKeys() ? "WritingAfterCompleted" : "Writing is not allowed after writer was completed.";
        internal static string UnflushedBytesNotSupported => UsingResourceKeys() ? "UnflushedBytesNotSupported" : "UnflushedBytes is not supported.";
    }
}
