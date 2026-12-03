// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.ComponentModel
{
    internal static class SR
    {
        internal static string InvalidArgumentValue => global::System.SR.UsingResourceKeys() ? "InvalidArgumentValue" : "Value of '{0}' cannot be empty.";
        internal static string InvalidNullArgument => global::System.SR.UsingResourceKeys() ? "InvalidNullArgument" : "Null is not a valid value for {0}.";
        internal static string BinaryFormatterMessage => global::System.SR.UsingResourceKeys() ? "BinaryFormatterMessage" : "BinaryFormatter serialization is obsolete and should not be used. See https://aka.ms/binaryformatter for more information.";
        internal static string RuntimeInstanceNotAllowed => global::System.SR.UsingResourceKeys() ? "RuntimeInstanceNotAllowed" : "Runtime instantiation of this attribute is not allowed.";

        // Upstream SR answers from the System.Resources.UseSystemResourceKeys switch.
        internal static bool UsingResourceKeys() => global::System.SR.UsingResourceKeys();

        // NetWasm strings for its platform boundaries.

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);

        internal static string Format(string format, params object?[] args) =>
            global::System.SR.Format(format, args);
    }
}
