// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Net.ServerSentEvents uses, from its Strings.resx at dotnet/runtime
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

        internal static string InvalidOperation_EnumerateOnlyOnce => UsingResourceKeys() ? "InvalidOperation_EnumerateOnlyOnce" : "The enumerable may be enumerated only once.";
        internal static string ArgumentException_CannotContainLineBreaks => UsingResourceKeys() ? "ArgumentException_CannotContainLineBreaks" : "The argument cannot contain line breaks.";
        internal static string ArgumentException_CannotBeNegative => UsingResourceKeys() ? "ArgumentException_CannotBeNegative" : "The argument cannot be a negative value.";
        internal static string InvalidDataException_SseExceededMaxLength => UsingResourceKeys() ? "InvalidDataException_SseExceededMaxLength" : "SSE data exceeds maximum allowed length.";
    }
}
