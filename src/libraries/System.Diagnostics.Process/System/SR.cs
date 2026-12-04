// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Diagnostics.Process uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Diagnostics.Process's Strings.resx at that commit.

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

        internal static string ProcessHostNotSupported => UsingResourceKeys() ? "ProcessHostNotSupported" : "Operating system processes are not available on this NetWasm platform.";
        internal static string ProcessStartWithPasswordAndDomainNotSupported => UsingResourceKeys() ? "ProcessStartWithPasswordAndDomainNotSupported" : "Starting a process as another user with a specified password and domain is not supported on this platform.";
        internal static string CantGetProcessStartInfo => UsingResourceKeys() ? "CantGetProcessStartInfo" : "Process was not started by this object, so requested information cannot be determined.";
        internal static string CantGetStandardError => UsingResourceKeys() ? "CantGetStandardError" : "StandardError has not been redirected.";
        internal static string CantGetStandardIn => UsingResourceKeys() ? "CantGetStandardIn" : "StandardIn has not been redirected.";
        internal static string CantGetStandardOut => UsingResourceKeys() ? "CantGetStandardOut" : "StandardOut has not been redirected or the process hasn't started yet.";
        internal static string CantMixSyncAsyncOperation => UsingResourceKeys() ? "CantMixSyncAsyncOperation" : "Cannot mix synchronous and asynchronous operation on process stream.";
        internal static string CantSetProcessStartInfo => UsingResourceKeys() ? "CantSetProcessStartInfo" : "Process is already associated with a real process, so the requested operation cannot be performed.";
        internal static string MissingProcess => UsingResourceKeys() ? "MissingProcess" : "Process with an Id of {0} is not running.";
        internal static string NoAssociatedProcess => UsingResourceKeys() ? "NoAssociatedProcess" : "No process is associated with this object.";
        internal static string NoAsyncOperation => UsingResourceKeys() ? "NoAsyncOperation" : "No async read operation is in progress on the stream.";
        internal static string NoProcessHandle => UsingResourceKeys() ? "NoProcessHandle" : "Process was not started by this object, so requested information cannot be determined.";
        internal static string NoProcessInfo => UsingResourceKeys() ? "NoProcessInfo" : "Process has exited, so the requested information is not available.";
        internal static string NotSupportedRemote => UsingResourceKeys() ? "NotSupportedRemote" : "Feature is not supported for remote machines.";
        internal static string PendingAsyncOperation => UsingResourceKeys() ? "PendingAsyncOperation" : "An async read operation has already been started on the stream.";
        internal static string ProcessIdRequired => UsingResourceKeys() ? "ProcessIdRequired" : "Feature requires a process identifier.";
        internal static string WaitTillExit => UsingResourceKeys() ? "WaitTillExit" : "Process must exit before requested information can be determined.";
        internal static string RemoteMachinesNotSupported => UsingResourceKeys() ? "RemoteMachinesNotSupported" : "Access to processes on remote machines is not supported on this platform.";
        internal static string ProcessStartSingleFeatureNotSupported => UsingResourceKeys() ? "ProcessStartSingleFeatureNotSupported" : "The {0} property is not supported on this platform.";
        internal static string ArgumentAndArgumentListInitialized => UsingResourceKeys() ? "ArgumentAndArgumentListInitialized" : "Only one of Arguments or ArgumentList may be used.";
        internal static string CantRedirectStreams => UsingResourceKeys() ? "CantRedirectStreams" : "The Process object must have the UseShellExecute property set to false in order to redirect IO streams.";
        internal static string FileNameMissing => UsingResourceKeys() ? "FileNameMissing" : "Cannot start process because a file name has not been provided.";
        internal static string StandardErrorEncodingNotAllowed => UsingResourceKeys() ? "StandardErrorEncodingNotAllowed" : "StandardErrorEncoding is only supported when standard error is redirected.";
        internal static string StandardInputEncodingNotAllowed => UsingResourceKeys() ? "StandardInputEncodingNotAllowed" : "StandardInputEncoding is only supported when standard input is redirected.";
        internal static string StandardOutputEncodingNotAllowed => UsingResourceKeys() ? "StandardOutputEncodingNotAllowed" : "StandardOutputEncoding is only supported when standard output is redirected.";
        internal static string NotSupportedRemoteThread => UsingResourceKeys() ? "NotSupportedRemoteThread" : "Feature is not supported for threads on remote computers.";
        internal static string WaitReasonUnavailable => UsingResourceKeys() ? "WaitReasonUnavailable" : "WaitReason is only available if the ThreadState is Wait.";
        internal static string Arg_InvalidHandle => UsingResourceKeys() ? "Arg_InvalidHandle" : "Invalid handle.";
        internal static string CantSetHandleAndRedirect => UsingResourceKeys() ? "CantSetHandleAndRedirect" : "The StandardInputHandle, StandardOutputHandle, and StandardErrorHandle properties cannot be used together with the corresponding RedirectStandardInput, RedirectStandardOutput, and RedirectStandardError properties.";
        internal static string CantSetRedirectForSafeProcessHandleStart => UsingResourceKeys() ? "CantSetRedirectForSafeProcessHandleStart" : "The RedirectStandardInput, RedirectStandardOutput, and RedirectStandardError properties cannot be used by SafeProcessHandle.Start or Process.StartAndForget. Use the StandardInputHandle, StandardOutputHandle, and StandardErrorHandle properties.";
        internal static string InheritedHandlesRequiresCreateProcess => UsingResourceKeys() ? "InheritedHandlesRequiresCreateProcess" : "The InheritedHandles property cannot be used with UseShellExecute or UserName.";
        internal static string InheritedHandles_MustNotContainDuplicates => UsingResourceKeys() ? "InheritedHandles_MustNotContainDuplicates" : "InheritedHandles must not contain duplicates.";
        internal static string InheritedHandles_OnlySelectedSafeHandlesAreSupported => UsingResourceKeys() ? "InheritedHandles_OnlySelectedSafeHandlesAreSupported" : "InheritedHandles only supports SafeFileHandle and SafePipeHandle. Other handle types are not supported.";
        internal static string KillOnParentExitCannotBeUsedWithUseShellExecute => UsingResourceKeys() ? "KillOnParentExitCannotBeUsedWithUseShellExecute" : "The KillOnParentExit property cannot be used with UseShellExecute.";
        internal static string RedirectStandardOutputAndErrorRequired => UsingResourceKeys() ? "RedirectStandardOutputAndErrorRequired" : "RedirectStandardOutput and RedirectStandardError must both be set to true when calling Process.{0} with a ProcessStartInfo.";
        internal static string StartDetachedNotCompatible => UsingResourceKeys() ? "StartDetachedNotCompatible" : "The StartDetached property cannot be used with UseShellExecute set to true.";
        internal static string StartSuspendedNotCompatible => UsingResourceKeys() ? "StartSuspendedNotCompatible" : "The StartSuspended property cannot be used with UseShellExecute set to true.";
        internal static string UseShellExecuteNotSupportedForScenario => UsingResourceKeys() ? "UseShellExecuteNotSupportedForScenario" : "UseShellExecute is not supported by Process.{0}. On Windows, shell execution may not create a new process, which would make it impossible to return a valid process ID.";
        internal static string ProcessHandleNotSupported => UsingResourceKeys() ? "ProcessHandleNotSupported" : "Process handles are not available on this NetWasm platform.";
        internal static string Argument_NullCharInEnvVar => UsingResourceKeys() ? "Argument_NullCharInEnvVar" : "Environment variable cannot contain a null character.";
    }
}
