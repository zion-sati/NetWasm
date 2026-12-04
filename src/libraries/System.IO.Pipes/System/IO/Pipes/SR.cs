// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.IO.Pipes
{
    internal static class SR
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

        internal static string ArgumentOutOfRange_DirectionModeInOutOrInOut => UsingResourceKeys() ? "ArgumentOutOfRange_DirectionModeInOutOrInOut" :
            "For named pipes, the pipe direction can be PipeDirection.In, PipeDirection.Out or PipeDirection.InOut. For anonymous pipes, the pipe direction can be PipeDirection.In or PipeDirection.Out.";
        internal static string ArgumentOutOfRange_HandleInheritabilityNoneOrInheritable => UsingResourceKeys() ? "ArgumentOutOfRange_HandleInheritabilityNoneOrInheritable" :
            "HandleInheritability.None or HandleInheritability.Inheritable required.";
        internal static string ArgumentOutOfRange_ImpersonationInvalid => UsingResourceKeys() ? "ArgumentOutOfRange_ImpersonationInvalid" :
            "TokenImpersonationLevel.None, TokenImpersonationLevel.Anonymous, TokenImpersonationLevel.Identification, TokenImpersonationLevel.Impersonation or TokenImpersonationLevel.Delegation required.";
        internal static string ArgumentOutOfRange_MaxNumServerInstances => UsingResourceKeys() ? "ArgumentOutOfRange_MaxNumServerInstances" :
            "maxNumberOfServerInstances must either be a value between 1 and 254, or NamedPipeServerStream.MaxAllowedServerInstances (to obtain the maximum number allowed by system resources).";
        internal static string ArgumentOutOfRange_OptionsInvalid => UsingResourceKeys() ? "ArgumentOutOfRange_OptionsInvalid" :
            "options contains an invalid flag.";
        internal static string ArgumentOutOfRange_TransmissionModeByteOrMsg => UsingResourceKeys() ? "ArgumentOutOfRange_TransmissionModeByteOrMsg" :
            "For named pipes, transmission mode can be TransmissionMode.Byte or PipeTransmissionMode.Message. For anonymous pipes, transmission mode can be TransmissionMode.Byte.";
        internal static string Argument_EmptyServerName => UsingResourceKeys() ? "Argument_EmptyServerName" :
            "serverName cannot be an empty string.  Use \\\\\\\".\\\\\\\" for current machine.";
        internal static string Argument_InvalidHandle => UsingResourceKeys() ? "Argument_InvalidHandle" :
            "Handle has been disposed or is invalid.";
        internal static string IO_EOF_ReadBeyondEOF => UsingResourceKeys() ? "IO_EOF_ReadBeyondEOF" :
            "Unable to read beyond the end of the stream.";
        internal static string IO_OperationAborted_Unexpected => UsingResourceKeys() ? "IO_OperationAborted_Unexpected" :
            "IO operation was aborted unexpectedly.";
        internal static string IO_PipeBroken => UsingResourceKeys() ? "IO_PipeBroken" :
            "Pipe is broken.";
        internal static string InvalidOperation_PipeAlreadyConnected => UsingResourceKeys() ? "InvalidOperation_PipeAlreadyConnected" :
            "Already in a connected state.";
        internal static string InvalidOperation_PipeAlreadyDisconnected => UsingResourceKeys() ? "InvalidOperation_PipeAlreadyDisconnected" :
            "Already in a disconnected state.";
        internal static string InvalidOperation_PipeDisconnected => UsingResourceKeys() ? "InvalidOperation_PipeDisconnected" :
            "Pipe is in a disconnected state.";
        internal static string InvalidOperation_PipeHandleNotSet => UsingResourceKeys() ? "InvalidOperation_PipeHandleNotSet" :
            "Pipe handle has not been set.  Did your PipeStream implementation call InitializeHandle?";
        internal static string InvalidOperation_PipeNotYetConnected => UsingResourceKeys() ? "InvalidOperation_PipeNotYetConnected" :
            "Pipe hasn't been connected yet.";
        internal static string InvalidOperation_PipeReadModeNotMessage => UsingResourceKeys() ? "InvalidOperation_PipeReadModeNotMessage" :
            "ReadMode is not of PipeTransmissionMode.Message.";
        internal static string NotSupported_AnonymousPipeMessagesNotSupported => UsingResourceKeys() ? "NotSupported_AnonymousPipeMessagesNotSupported" :
            "Anonymous pipes do not support PipeTransmissionMode.Message ReadMode.";
        internal static string NotSupported_AnonymousPipeUnidirectional => UsingResourceKeys() ? "NotSupported_AnonymousPipeUnidirectional" :
            "Anonymous pipes can only be in one direction.";
        internal static string NotSupported_UnreadableStream => UsingResourceKeys() ? "NotSupported_UnreadableStream" :
            "Stream does not support reading.";
        internal static string NotSupported_UnseekableStream => UsingResourceKeys() ? "NotSupported_UnseekableStream" :
            "Stream does not support seeking.";
        internal static string NotSupported_UnwritableStream => UsingResourceKeys() ? "NotSupported_UnwritableStream" :
            "Stream does not support writing.";
        internal static string ObjectDisposed_PipeClosed => UsingResourceKeys() ? "ObjectDisposed_PipeClosed" :
            "Cannot access a closed pipe.";
        internal static string Pipes_PlatformNotSupported => UsingResourceKeys() ? "Pipes_PlatformNotSupported" :
            "System.IO.Pipes is not supported on this platform.";
    }
}
