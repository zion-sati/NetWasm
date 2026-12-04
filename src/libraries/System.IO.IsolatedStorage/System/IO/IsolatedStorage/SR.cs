// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.IO.IsolatedStorage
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

        internal static string IsolatedStorage_ApplicationUndefined => UsingResourceKeys() ? "IsolatedStorage_ApplicationUndefined" :
            "Application cannot be determined on an Assembly or Domain store.";
        internal static string IsolatedStorage_AssemblyUndefined => UsingResourceKeys() ? "IsolatedStorage_AssemblyUndefined" :
            "Assembly cannot be determined for an Application store.";
        internal static string IsolatedStorage_CurrentSizeUndefined => UsingResourceKeys() ? "IsolatedStorage_CurrentSizeUndefined" :
            "Current size cannot be determined for this store.";
        internal static string IsolatedStorage_Exception => UsingResourceKeys() ? "IsolatedStorage_Exception" :
            "An error occurred while accessing IsolatedStorage.";
        internal static string IsolatedStorage_PlatformNotSupported => UsingResourceKeys() ? "IsolatedStorage_PlatformNotSupported" :
            "System.IO.IsolatedStorage is not supported on this platform.";
        internal static string IsolatedStorage_QuotaIsUndefined => UsingResourceKeys() ? "IsolatedStorage_QuotaIsUndefined" :
            "{0} is not defined for this store. An operation was performed that requires access to {0}. Stores obtained using enumeration APIs do not have a well-defined {0}, since partial evidence is used to open the store.";
        internal static string IsolatedStorage_Scope_Invalid => UsingResourceKeys() ? "IsolatedStorage_Scope_Invalid" :
            "Invalid scope.";
        internal static string IsolatedStorage_Init => UsingResourceKeys() ? "IsolatedStorage_Init" : "Initialization failed.";
        internal static string IsolatedStorage_CreateDirectory => UsingResourceKeys() ? "IsolatedStorage_CreateDirectory" : "Unable to create directory.";
        internal static string IsolatedStorage_DeleteDirectories => UsingResourceKeys() ? "IsolatedStorage_DeleteDirectories" : "Unable to delete; directory or files in the directory could be in use.";
        internal static string IsolatedStorage_DeleteDirectory => UsingResourceKeys() ? "IsolatedStorage_DeleteDirectory" : "Unable to delete, directory not empty or does not exist.";
        internal static string IsolatedStorage_DeleteFile => UsingResourceKeys() ? "IsolatedStorage_DeleteFile" : "Unable to delete file.";
        internal static string IsolatedStorage_NotValidOnDesktop => UsingResourceKeys() ? "IsolatedStorage_NotValidOnDesktop" : "The Site scope is currently not supported.";
        internal static string IsolatedStorage_Operation => UsingResourceKeys() ? "IsolatedStorage_Operation" : "Operation not permitted.";
        internal static string IsolatedStorage_Scope_U_R_M => UsingResourceKeys() ? "IsolatedStorage_Scope_U_R_M" : "Invalid scope, expected User, User|Roaming or Machine.";
        internal static string IsolatedStorage_StoreNotOpen => UsingResourceKeys() ? "IsolatedStorage_StoreNotOpen" : "Store must be open for this operation.";
        internal static string PathNotFound_Path => UsingResourceKeys() ? "PathNotFound_Path" : "Could not find a part of the path '{0}'.";
        internal static string PlatformNotSupported_CAS => UsingResourceKeys() ? "PlatformNotSupported_CAS" : "Code Access Security is not supported on this platform.";
        internal static string IsolatedStorage_FileOpenMode => UsingResourceKeys() ? "IsolatedStorage_FileOpenMode" : "Invalid mode, see System.IO.FileMode.";
        internal static string IsolatedStorage_Operation_ISFS => UsingResourceKeys() ? "IsolatedStorage_Operation_ISFS" : "Operation not permitted on IsolatedStorageFileStream.";
        internal static string IsolatedStorage_Path => UsingResourceKeys() ? "IsolatedStorage_Path" : "Path must be a valid file name.";
    }
}
