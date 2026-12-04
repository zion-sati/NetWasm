// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Runtime.InteropServices uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Runtime.InteropServices's Strings.resx at that commit.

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

        internal static string AmbiguousMatch_MultipleEventInterfaceAttributes => UsingResourceKeys() ? "AmbiguousMatch_MultipleEventInterfaceAttributes" : "More than one ComEventInterfaceAttribute found for '{0}' on the declaring interface of the event.";
        internal static string InvalidOperation_NoComEventInterfaceAttribute => UsingResourceKeys() ? "InvalidOperation_NoComEventInterfaceAttribute" : "Event invocation for COM objects requires the declaring interface of the event to be attributed with ComEventInterfaceAttribute.";
        internal static string InvalidOperation_NoDispIdAttribute => UsingResourceKeys() ? "InvalidOperation_NoDispIdAttribute" : "Event invocation for COM objects requires event to be attributed with DispIdAttribute.";
        internal static string PlatformNotSupported_EventReflection => UsingResourceKeys() ? "PlatformNotSupported_EventReflection" : "COM-aware event lookup reads the event through reflection, which NetWasm does not support.";
        internal static string Arg_InvalidThreshold => UsingResourceKeys() ? "Arg_InvalidThreshold" : "maximumThreshold cannot be less than initialThreshold.";
        internal static string Arg_NeedNonNegNumRequired => UsingResourceKeys() ? "Arg_NeedNonNegNumRequired" : "Non-negative number required.";
        internal static string ComVariantMarshaller_ManagedTypeNotSupported => UsingResourceKeys() ? "ComVariantMarshaller_ManagedTypeNotSupported" : "Type of managed object is not supported for marshalling as ComVariant.";
        internal static string ComVariantMarshaller_UnmanagedTypeNotSupported => UsingResourceKeys() ? "ComVariantMarshaller_UnmanagedTypeNotSupported" : "Type of unmanaged variant is not supported for marshalling to a managed object.";
        internal static string InvalidOperation_HCCountOverflow => UsingResourceKeys() ? "InvalidOperation_HCCountOverflow" : "Handle collector count overflows or underflows.";
    }
}
