// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Threading.Tasks.Dataflow uses, from its Strings.resx at dotnet/runtime
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce. Upstream generates this class from the .resx; the library formats none
// of them, so it has no Format members.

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

        internal static string ArgumentOutOfRange_BatchSizeMustBeNoGreaterThanBoundedCapacity => UsingResourceKeys() ? "ArgumentOutOfRange_BatchSizeMustBeNoGreaterThanBoundedCapacity" : "Number must be no greater than the value specified in BoundedCapacity.";
        internal static string ArgumentOutOfRange_GenericPositive => UsingResourceKeys() ? "ArgumentOutOfRange_GenericPositive" : "Number must be positive.";
        internal static string ArgumentOutOfRange_NeedNonNegOrNegative1 => UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegOrNegative1" : "Number must be either non-negative and less than or equal to Int32.MaxValue or -1";
        internal static string Argument_BoundedCapacityNotSupported => UsingResourceKeys() ? "Argument_BoundedCapacityNotSupported" : "BoundedCapacity must be Unbounded or -1 for this dataflow block.";
        internal static string Argument_CantConsumeFromANullSource => UsingResourceKeys() ? "Argument_CantConsumeFromANullSource" : "The argument must be false if no source from which to consume is specified.";
        internal static string Argument_InvalidMessageHeader => UsingResourceKeys() ? "Argument_InvalidMessageHeader" : "The DataflowMessageHeader instance does not represent a valid message header.";
        internal static string Argument_InvalidMessageId => UsingResourceKeys() ? "Argument_InvalidMessageId" : "To construct a DataflowMessageHeader instance, either pass a non-zero value or use the parameterless constructor.";
        internal static string Argument_NonGreedyNotSupported => UsingResourceKeys() ? "Argument_NonGreedyNotSupported" : "Greedy must be true for this dataflow block.";
        internal static string InvalidOperation_DataNotAvailableForReceive => UsingResourceKeys() ? "InvalidOperation_DataNotAvailableForReceive" : "The source completed without providing data to receive.";
        internal static string InvalidOperation_FailedToConsumeReservedMessage => UsingResourceKeys() ? "InvalidOperation_FailedToConsumeReservedMessage" : "The target block failed to consume a message it had successfully reserved.";
        internal static string InvalidOperation_MessageNotReservedByTarget => UsingResourceKeys() ? "InvalidOperation_MessageNotReservedByTarget" : "The target does not have the message reserved.";
        internal static string NotSupported_MemberNotNeeded => UsingResourceKeys() ? "NotSupported_MemberNotNeeded" : "This member is not supported on this dataflow block. The block is intended for a specific purpose that does not utilize this member.";
        internal static string InvalidOperation_ErrorDuringCleanup => UsingResourceKeys() ? "InvalidOperation_ErrorDuringCleanup" : "An error occurred while linking up the target or during the cleanup after completion.";
    }
}
