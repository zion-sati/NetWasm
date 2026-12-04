// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.ComponentModel.Primitives uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.ComponentModel.Primitives's Strings.resx at that commit.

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

        internal static string InvalidEnumArgument => UsingResourceKeys() ? "InvalidEnumArgument" : "The value of argument '{0}' ({1}) is invalid for Enum type '{2}'.";
        internal static string PropertyCategoryAction => UsingResourceKeys() ? "PropertyCategoryAction" : "Action";
        internal static string PropertyCategoryAppearance => UsingResourceKeys() ? "PropertyCategoryAppearance" : "Appearance";
        internal static string PropertyCategoryAsynchronous => UsingResourceKeys() ? "PropertyCategoryAsynchronous" : "Asynchronous";
        internal static string PropertyCategoryBehavior => UsingResourceKeys() ? "PropertyCategoryBehavior" : "Behavior";
        internal static string PropertyCategoryConfig => UsingResourceKeys() ? "PropertyCategoryConfig" : "Configurations";
        internal static string PropertyCategoryData => UsingResourceKeys() ? "PropertyCategoryData" : "Data";
        internal static string PropertyCategoryDDE => UsingResourceKeys() ? "PropertyCategoryDDE" : "DDE";
        internal static string PropertyCategoryDefault => UsingResourceKeys() ? "PropertyCategoryDefault" : "Misc";
        internal static string PropertyCategoryDesign => UsingResourceKeys() ? "PropertyCategoryDesign" : "Design";
        internal static string PropertyCategoryDragDrop => UsingResourceKeys() ? "PropertyCategoryDragDrop" : "Drag Drop";
        internal static string PropertyCategoryFocus => UsingResourceKeys() ? "PropertyCategoryFocus" : "Focus";
        internal static string PropertyCategoryFont => UsingResourceKeys() ? "PropertyCategoryFont" : "Font";
        internal static string PropertyCategoryFormat => UsingResourceKeys() ? "PropertyCategoryFormat" : "Format";
        internal static string PropertyCategoryKey => UsingResourceKeys() ? "PropertyCategoryKey" : "Key";
        internal static string PropertyCategoryLayout => UsingResourceKeys() ? "PropertyCategoryLayout" : "Layout";
        internal static string PropertyCategoryList => UsingResourceKeys() ? "PropertyCategoryList" : "List";
        internal static string PropertyCategoryMouse => UsingResourceKeys() ? "PropertyCategoryMouse" : "Mouse";
        internal static string PropertyCategoryPosition => UsingResourceKeys() ? "PropertyCategoryPosition" : "Position";
        internal static string PropertyCategoryScale => UsingResourceKeys() ? "PropertyCategoryScale" : "Scale";
        internal static string PropertyCategoryText => UsingResourceKeys() ? "PropertyCategoryText" : "Text";
        internal static string PropertyCategoryWindowStyle => UsingResourceKeys() ? "PropertyCategoryWindowStyle" : "Window Style";
    }
}
