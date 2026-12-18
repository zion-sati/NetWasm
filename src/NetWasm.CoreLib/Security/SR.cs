// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Security
{
    internal static class SR
    {
        internal static string ArgumentNull_Child => global::System.SR.UsingResourceKeys() ? "ArgumentNull_Child" : "Cannot have a null child.";
        internal static string Argument_AttributeNamesMustBeUnique => global::System.SR.UsingResourceKeys() ? "Argument_AttributeNamesMustBeUnique" : "Attribute names must be unique.";
        internal static string Argument_InvalidElementName => global::System.SR.UsingResourceKeys() ? "Argument_InvalidElementName" : "Invalid element name '{0}'.";
        internal static string Argument_InvalidElementTag => global::System.SR.UsingResourceKeys() ? "Argument_InvalidElementTag" : "Invalid element tag '{0}'.";
        internal static string Argument_InvalidElementText => global::System.SR.UsingResourceKeys() ? "Argument_InvalidElementText" : "Invalid element text '{0}'.";
        internal static string Argument_InvalidElementValue => global::System.SR.UsingResourceKeys() ? "Argument_InvalidElementValue" : "Invalid element value '{0}'.";
        internal static string ArgumentOutOfRange_Capacity => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Capacity" : "Capacity exceeds maximum capacity.";
        internal static string ArgumentOutOfRange_IndexString => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexString" : "Index was out of range. Must be non-negative and less than the length of the string.";
        internal static string InvalidOperation_ReadOnly => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ReadOnly" : "Instance is read-only.";
        // PermissionSet's Deny, PermitOnly and ConvertPermissionSet.
        internal static string PlatformNotSupported_CAS => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_CAS" : "Code Access Security is not supported on this platform.";
        internal static string Arg_SecurityException => global::System.SR.UsingResourceKeys() ? "Arg_SecurityException" : "Security error.";
        internal static string Verification_Exception => global::System.SR.UsingResourceKeys() ? "Verification_Exception" : "Operation could destabilize the runtime.";

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
    }
}
