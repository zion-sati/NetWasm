// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Collections.Specialized uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Collections.Specialized's Strings.resx at that commit.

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

        internal static string Argument_ImplementIComparable => UsingResourceKeys() ? "Argument_ImplementIComparable" : "At least one object must implement IComparable.";

        internal static string Argument_AddingDuplicate => UsingResourceKeys() ? "Argument_AddingDuplicate" : "An item with the same key has already been added. Key: {0}";
        internal static string InvalidOperation_EnumFailedVersion => UsingResourceKeys() ? "InvalidOperation_EnumFailedVersion" : "Collection was modified after the enumerator was instantiated.";
        internal static string InvalidOperation_EnumOpCantHappen => UsingResourceKeys() ? "InvalidOperation_EnumOpCantHappen" : "Enumeration has either not started or has already finished.";
        internal static string Arg_MultiRank => UsingResourceKeys() ? "Arg_MultiRank" : "Multi dimension array is not supported on this operation.";
        internal static string Arg_InsufficientSpace => UsingResourceKeys() ? "Arg_InsufficientSpace" : "Insufficient space in the target location to copy the information.";
        internal static string CollectionReadOnly => UsingResourceKeys() ? "CollectionReadOnly" : "Collection is read-only.";
        internal static string BitVectorFull => UsingResourceKeys() ? "BitVectorFull" : "Bit vector is full.";
        internal static string OrderedDictionary_ReadOnly => UsingResourceKeys() ? "OrderedDictionary_ReadOnly" : "The OrderedDictionary is read-only and cannot be modified.";
        internal static string Serialization_InvalidOnDeser => UsingResourceKeys() ? "Serialization_InvalidOnDeser" : "OnDeserialization method was called while the object was not being deserialized.";
        internal static string NotSupported_KeyCollectionSet => UsingResourceKeys() ? "NotSupported_KeyCollectionSet" : "Mutating a key collection derived from a dictionary is not allowed.";
        internal static string NotSupported_ValueCollectionSet => UsingResourceKeys() ? "NotSupported_ValueCollectionSet" : "Mutating a value collection derived from a dictionary is not allowed.";
    }
}
