// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Net
{
    internal static class SR
    {
        internal static string InvalidOperation_EnumFailedVersion => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumFailedVersion" : "Collection was modified after the enumerator was instantiated.";
        internal static string InvalidOperation_EnumOpCantHappen => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumOpCantHappen" : "Enumeration has either not started or has already finished.";
        internal static string bad_endpoint_string => global::System.SR.UsingResourceKeys() ? "bad_endpoint_string" : "An invalid IPEndPoint was specified.";
        internal static string net_bad_ip_network => global::System.SR.UsingResourceKeys() ? "net_bad_ip_network" : "An invalid IP network was specified.";
        internal static string net_InvalidAddressFamily => global::System.SR.UsingResourceKeys() ? "net_InvalidAddressFamily" : "The AddressFamily {0} is not valid for the {1} end point, use {2} instead.";
        internal static string net_InvalidSocketAddressSize => global::System.SR.UsingResourceKeys() ? "net_InvalidSocketAddressSize" : "The supplied {0} is an invalid size for the {1} end point.";
        internal static string net_WebHeaderInvalidCRLFChars => global::System.SR.UsingResourceKeys() ? "net_WebHeaderInvalidCRLFChars" : "Specified value has invalid CRLF characters.";
        internal static string net_WebHeaderInvalidControlChars => global::System.SR.UsingResourceKeys() ? "net_WebHeaderInvalidControlChars" : "Specified value has invalid Control characters.";
        internal static string net_WebHeaderInvalidHeaderChars => global::System.SR.UsingResourceKeys() ? "net_WebHeaderInvalidHeaderChars" : "Specified value '{0}' has invalid HTTP Header characters.";
        internal static string net_container_add_cookie => global::System.SR.UsingResourceKeys() ? "net_container_add_cookie" : "An error occurred when adding a cookie to the container.";
        internal static string net_cookie_attribute => global::System.SR.UsingResourceKeys() ? "net_cookie_attribute" : "The '{0}'='{1}' part of the cookie is invalid.";
        internal static string net_cookie_capacity_range => global::System.SR.UsingResourceKeys() ? "net_cookie_capacity_range" : "'{0}' has to be greater than '{1}' and less than '{2}'.";
        internal static string net_cookie_format => global::System.SR.UsingResourceKeys() ? "net_cookie_format" : "Cookie format error.";
        internal static string net_cookie_parse_header => global::System.SR.UsingResourceKeys() ? "net_cookie_parse_header" : "An error occurred when parsing the Cookie header for Uri '{0}'.";
        internal static string net_cookie_size => global::System.SR.UsingResourceKeys() ? "net_cookie_size" : "The value size of the cookie is '{0}'. This exceeds the configured maximum size, which is '{1}'.";
        internal static string net_emptystringcall => global::System.SR.UsingResourceKeys() ? "net_emptystringcall" : "The parameter '{0}' cannot be an empty string.";
        internal static string net_hostname_invalid_character => global::System.SR.UsingResourceKeys() ? "net_hostname_invalid_character" : "The host name contains an invalid character.";
        internal static string net_invalid_ip_addr => global::System.SR.UsingResourceKeys() ? "net_invalid_ip_addr" : "IPv4 address 0.0.0.0 and IPv6 address ::0 are unspecified addresses that cannot be used as a target address.";
        internal static string net_sockets_invalid_optionValue_all => global::System.SR.UsingResourceKeys() ? "net_sockets_invalid_optionValue_all" : "The specified value is not valid.";
        internal static string net_toolong => global::System.SR.UsingResourceKeys() ? "net_toolong" : "The size of {0} is too long. It cannot be longer than {1} characters.";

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
