// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Threading uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Threading's Strings.resx at that commit.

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

        internal static string HostExecutionContextManager_InvalidOperation_CannotOverrideSetWithoutRevert => UsingResourceKeys() ? "HostExecutionContextManager_InvalidOperation_CannotOverrideSetWithoutRevert" : "Must override both HostExecutionContextManager.SetHostExecutionContext and HostExecutionContextManager.Revert.";
        internal static string HostExecutionContextManager_InvalidOperation_CannotUseSwitcherOtherThread => UsingResourceKeys() ? "HostExecutionContextManager_InvalidOperation_CannotUseSwitcherOtherThread" : "Undo operation must be performed on the thread where the corresponding context was Set.";
        internal static string HostExecutionContextManager_InvalidOperation_NotNewCaptureContext => UsingResourceKeys() ? "HostExecutionContextManager_InvalidOperation_NotNewCaptureContext" : "Cannot apply a context that has been marshaled across AppDomains, that was not acquired through a Capture operation or that has already been the argument to a Set call.";
        internal static string BarrierPostPhaseException => UsingResourceKeys() ? "BarrierPostPhaseException" : "The postPhaseAction failed with an exception.";
        internal static string Barrier_AddParticipants_Overflow_ArgumentOutOfRange => UsingResourceKeys() ? "Barrier_AddParticipants_Overflow_ArgumentOutOfRange" : "Adding participantCount participants would result in the number of participants exceeding the maximum number allowed.";
        internal static string Barrier_InvalidOperation_CalledFromPHA => UsingResourceKeys() ? "Barrier_InvalidOperation_CalledFromPHA" : "This method may not be called from within the postPhaseAction.";
        internal static string Barrier_RemoveParticipants_ArgumentOutOfRange => UsingResourceKeys() ? "Barrier_RemoveParticipants_ArgumentOutOfRange" : "The participantCount argument must be less than or equal the number of participants.";
        internal static string Barrier_RemoveParticipants_InvalidOperation => UsingResourceKeys() ? "Barrier_RemoveParticipants_InvalidOperation" : "The participantCount argument is greater than the number of participants that haven't yet arrived at the barrier in this phase.";
        internal static string Barrier_SignalAndWait_ArgumentOutOfRange => UsingResourceKeys() ? "Barrier_SignalAndWait_ArgumentOutOfRange" : "The specified timeout must represent a value between -1 and Int32.MaxValue, inclusive.";
        internal static string Barrier_SignalAndWait_InvalidOperation_ThreadsExceeded => UsingResourceKeys() ? "Barrier_SignalAndWait_InvalidOperation_ThreadsExceeded" : "The number of threads using the barrier exceeded the total number of registered participants.";
        internal static string Barrier_SignalAndWait_InvalidOperation_ZeroTotal => UsingResourceKeys() ? "Barrier_SignalAndWait_InvalidOperation_ZeroTotal" : "The barrier has no registered participants.";
        internal static string Common_OperationCanceled => UsingResourceKeys() ? "Common_OperationCanceled" : "The operation was canceled.";
        internal static string CountdownEvent_Decrement_BelowZero => UsingResourceKeys() ? "CountdownEvent_Decrement_BelowZero" : "Invalid attempt made to decrement the event's count below zero.";
        internal static string CountdownEvent_Increment_AlreadyMax => UsingResourceKeys() ? "CountdownEvent_Increment_AlreadyMax" : "The increment operation would cause the CurrentCount to overflow.";
        internal static string CountdownEvent_Increment_AlreadyZero => UsingResourceKeys() ? "CountdownEvent_Increment_AlreadyZero" : "The event is already signaled and cannot be incremented.";
        internal static string ExceptionFromHResult => UsingResourceKeys() ? "ExceptionFromHResult" : "(Exception from HRESULT: 0x{0:X})";
        internal static string Overflow_UInt16 => UsingResourceKeys() ? "Overflow_UInt16" : "Value was either too large or too small for a UInt16.";
        internal static string ReaderWriterLock_InvalidLockCookie => UsingResourceKeys() ? "ReaderWriterLock_InvalidLockCookie" : "The specified lock cookie is invalid for this operation. {0}";
        internal static string ReaderWriterLock_NotOwner => UsingResourceKeys() ? "ReaderWriterLock_NotOwner" : "Attempt to release a lock that is not owned by the calling thread. {0}";
        internal static string ReaderWriterLock_RestoreLockWithOwnedLocks => UsingResourceKeys() ? "ReaderWriterLock_RestoreLockWithOwnedLocks" : "ReaderWriterLock.RestoreLock was called without releasing all locks acquired since the call to ReleaseLock.";
        internal static string ReaderWriterLock_Timeout => UsingResourceKeys() ? "ReaderWriterLock_Timeout" : "The operation has timed out. {0}";
    }
}
