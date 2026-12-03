// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// NetWasm adaptation of the pinned DiagnosticSource resource identifiers.
// Values remain stable for the retained public behavior; excluded resource paths are omitted.

using System;

namespace System.Diagnostics
{
    internal static class SR
    {
        internal static string DebugAssertBanner => global::System.SR.UsingResourceKeys() ? "DebugAssertBanner" : "---- DEBUG ASSERTION FAILED ----";
        internal static string DebugAssertLongMessage => global::System.SR.UsingResourceKeys() ? "DebugAssertLongMessage" : "---- Assert Long Message ----";
        internal static string DebugAssertShortMessage => global::System.SR.UsingResourceKeys() ? "DebugAssertShortMessage" : "---- Assert Short Message ----";
        internal static string ActivityIdFormatInvalid => global::System.SR.UsingResourceKeys() ? "ActivityIdFormatInvalid" : "\"Value must be a valid ActivityIdFormat value\"";
        internal static string ActivityListener_RefreshSourceFilters_PredicateThrew => global::System.SR.UsingResourceKeys() ? "ActivityListener_RefreshSourceFilters_PredicateThrew" : "One or more 'ShouldListenTo' callbacks threw while refreshing the listener's source filters. See InnerExceptions for details.";
        internal static string ActivityNotRunning => global::System.SR.UsingResourceKeys() ? "ActivityNotRunning" : "Trying to set an Activity that is not running";
        internal static string ActivityNotStarted => global::System.SR.UsingResourceKeys() ? "ActivityNotStarted" : "\"Can not stop an Activity that was not started\"";
        internal static string ActivityAddExceptionNotSupported => global::System.SR.UsingResourceKeys() ? "ActivityAddExceptionNotSupported" : "Activity.AddException is not supported by the portable diagnostics profile.";
        internal static string ActivitySetParentAlreadyStarted => global::System.SR.UsingResourceKeys() ? "ActivitySetParentAlreadyStarted" : "\"Can not set parent on already started Activity\"";
        internal static string ActivityStartAlreadyStarted => global::System.SR.UsingResourceKeys() ? "ActivityStartAlreadyStarted" : "\"Can not start an Activity that was already started\"";
        internal static string Arg_BufferTooSmall => global::System.SR.UsingResourceKeys() ? "Arg_BufferTooSmall" : "Destination buffer is not long enough to copy all the items in the list.";
        internal static string EndTimeNotUtc => global::System.SR.UsingResourceKeys() ? "EndTimeNotUtc" : "\"EndTime is not UTC\"";
        internal static string InvalidActivitySourceScope => global::System.SR.UsingResourceKeys() ? "InvalidActivitySourceScope" : "The activity source factory does not allow a custom scope value when creating an activity source.";
        internal static string InvalidTraceParent => global::System.SR.UsingResourceKeys() ? "InvalidTraceParent" : "\"Invalid trace parent.\"";
        internal static string KeyAlreadyExist => global::System.SR.UsingResourceKeys() ? "KeyAlreadyExist" : "\"The collection already contains item with same key '{0}''\"";
        internal static string OperationNameInvalid => global::System.SR.UsingResourceKeys() ? "OperationNameInvalid" : "\"OperationName must not be null or empty\"";
        internal static string ParentIdAlreadySet => global::System.SR.UsingResourceKeys() ? "ParentIdAlreadySet" : "\"ParentId is already set\"";
        internal static string ParentIdInvalid => global::System.SR.UsingResourceKeys() ? "ParentIdInvalid" : "\"ParentId must not be null or empty\"";
        internal static string SetFormatOnStartedActivity => global::System.SR.UsingResourceKeys() ? "SetFormatOnStartedActivity" : "\"Can not change format for an activity that was already started\"";
        internal static string SetParentIdOnActivityWithParent => global::System.SR.UsingResourceKeys() ? "SetParentIdOnActivityWithParent" : "\"Can not set ParentId on activity which has parent\"";
        internal static string StartTimeNotUtc => global::System.SR.UsingResourceKeys() ? "StartTimeNotUtc" : "\"StartTime is not UTC\"";
        internal static string InvalidHistogramExplicitBucketBoundaries => global::System.SR.UsingResourceKeys() ? "InvalidHistogramExplicitBucketBoundaries" : "Histogram explicit bucket boundaries must be specified in ascending order and cannot contain duplicate values.";
        internal static string UnsupportedType => global::System.SR.UsingResourceKeys() ? "UnsupportedType" : "The metric value type is not supported by the portable diagnostics profile.";

        // System.Diagnostics.Process resources (dotnet/runtime 474ed96 Strings.resx) and the NetWasm
        // platform-boundary messages for processes, process handles, stack traces and file versions.
        internal static string StackTraceNotSupported => global::System.SR.UsingResourceKeys() ? "StackTraceNotSupported" : "Stack trace capture requires NetWasm's managed stack trace instrumentation (NetWasmManagedStackTrace).";
        internal static string Arg_UnreachableException => global::System.SR.UsingResourceKeys() ? "Arg_UnreachableException" : "The program executed an instruction that was thought to be unreachable.";

        // Under System.Resources.UseSystemResourceKeys, the key and its arguments, as upstream's SR.Format writes them.
        internal static string Format(string format, object? arg) =>
            global::System.SR.UsingResourceKeys() ? string.Join(", ", format, arg) :
            format.Replace("{0}", arg?.ToString() ?? string.Empty);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.UsingResourceKeys() ? string.Join(", ", format, arg0, arg1) :
            format.Replace("{0}", arg0?.ToString() ?? string.Empty)
                .Replace("{1}", arg1?.ToString() ?? string.Empty);
    }
}
