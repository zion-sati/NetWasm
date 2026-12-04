// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Diagnostics.TraceSource uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Diagnostics.TraceSource's Strings.resx at that commit.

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

        internal static string DebugAssertBanner => UsingResourceKeys() ? "DebugAssertBanner" : "---- DEBUG ASSERTION FAILED ----";
        internal static string DebugAssertLongMessage => UsingResourceKeys() ? "DebugAssertLongMessage" : "---- Assert Long Message ----";
        internal static string DebugAssertShortMessage => UsingResourceKeys() ? "DebugAssertShortMessage" : "---- Assert Short Message ----";
        internal static string ExceptionOccurred => UsingResourceKeys() ? "ExceptionOccurred" : "An exception occurred while writing to the log file {0}: {1}.";
        internal static string TraceListenerFail => UsingResourceKeys() ? "TraceListenerFail" : "Fail:";
        internal static string TraceListenerIndentSize => UsingResourceKeys() ? "TraceListenerIndentSize" : "The IndentSize property must be non-negative.";
        internal static string MustAddListener => UsingResourceKeys() ? "MustAddListener" : "Only TraceListeners can be added to a TraceListenerCollection.";
        internal static string TraceSwitchInvalidLevel => UsingResourceKeys() ? "TraceSwitchInvalidLevel" : "The Level must be set to a value in the enumeration TraceLevel.";
        internal static string TraceSwitchLevelTooHigh => UsingResourceKeys() ? "TraceSwitchLevelTooHigh" : "Attempted to set {0} to a value that is too high.  Setting level to TraceLevel.Verbose";
        internal static string TraceSwitchLevelTooLow => UsingResourceKeys() ? "TraceSwitchLevelTooLow" : "Attempted to set {0} to a value that is too low.  Setting level to TraceLevel.Off";
        internal static string AttributeNotSupported => UsingResourceKeys() ? "AttributeNotSupported" : "'{0}' is not a valid attribute for type '{1}'.";
    }
}
