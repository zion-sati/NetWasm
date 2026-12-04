// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Net.WebSockets.Client uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Net.WebSockets.Client's Strings.resx at that commit.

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

        internal static string net_WebSockets_InvalidCharInProtocolString => UsingResourceKeys() ? "net_WebSockets_InvalidCharInProtocolString" : "The WebSocket protocol '{0}' is invalid because it contains the invalid character '{1}'.";
        internal static string net_WebSockets_InvalidCloseStatusCode => UsingResourceKeys() ? "net_WebSockets_InvalidCloseStatusCode" : "The close status code '{0}' is reserved for system use only and cannot be specified when calling this method.";
        internal static string net_WebSockets_InvalidCloseStatusDescription => UsingResourceKeys() ? "net_WebSockets_InvalidCloseStatusDescription" : "The close status description '{0}' is too long. The UTF-8 representation of the status description must not be longer than {1} bytes.";
        internal static string net_WebSockets_ReasonNotNull => UsingResourceKeys() ? "net_WebSockets_ReasonNotNull" : "The close status description '{0}' is invalid. When using close status code '{1}' the description must be null.";
        internal static string net_WebSockets_AlreadyStarted => UsingResourceKeys() ? "net_WebSockets_AlreadyStarted" : "The WebSocket has already been started.";
        internal static string net_WebSockets_NotConnected => UsingResourceKeys() ? "net_WebSockets_NotConnected" : "The WebSocket is not connected.";
        internal static string net_WebSockets_Scheme => UsingResourceKeys() ? "net_WebSockets_Scheme" : "Only Uris starting with 'ws://' or 'wss://' are supported.";
        internal static string net_uri_NotAbsolute => UsingResourceKeys() ? "net_uri_NotAbsolute" : "This operation is not supported for a relative URI.";
        internal static string net_WebSockets_ArgumentOutOfRange_TooSmall => UsingResourceKeys() ? "net_WebSockets_ArgumentOutOfRange_TooSmall" : "The argument must be a value greater than {0}.";
        internal static string net_WebSockets_NoDuplicateProtocol => UsingResourceKeys() ? "net_WebSockets_NoDuplicateProtocol" : "Duplicate protocols are not allowed: '{0}'.";
        internal static string net_WebSockets_AcceptUnsupportedProtocol => UsingResourceKeys() ? "net_WebSockets_AcceptUnsupportedProtocol" : "The WebSocket client request requested '{0}' protocol(s), but server is only accepting '{1}' protocol(s).";
        internal static string net_WebSockets_ClientWindowBitsNegotiationFailure => UsingResourceKeys() ? "net_WebSockets_ClientWindowBitsNegotiationFailure" : "The WebSocket failed to negotiate max client window bits. The client requested {0} but the server responded with {1}.";
        internal static string net_WebSockets_CompressionNotAvailable => UsingResourceKeys() ? "net_WebSockets_CompressionNotAvailable" : "WebSocket per-message compression is not available on this NetWasm platform.";
        internal static string net_WebSockets_ConnectStatusExpected => UsingResourceKeys() ? "net_WebSockets_ConnectStatusExpected" : "The server returned status code '{0}' when status code '{1}' was expected.";
        internal static string net_WebSockets_CustomInvokerRequiredForHttp2 => UsingResourceKeys() ? "net_WebSockets_CustomInvokerRequiredForHttp2" : "An HttpMessageInvoker instance must be passed to ConnectAsync when using HTTP/2.";
        internal static string net_WebSockets_InvalidResponseHeader => UsingResourceKeys() ? "net_WebSockets_InvalidResponseHeader" : "The '{0}' header value '{1}' is invalid.";
        internal static string net_WebSockets_MissingResponseHeader => UsingResourceKeys() ? "net_WebSockets_MissingResponseHeader" : "The server's response was missing the required header '{0}'.";
        internal static string net_WebSockets_ServerWindowBitsNegotiationFailure => UsingResourceKeys() ? "net_WebSockets_ServerWindowBitsNegotiationFailure" : "The WebSocket failed to negotiate max server window bits. The client requested {0} but the server responded with {1}.";
        internal static string net_webstatus_ConnectFailure => UsingResourceKeys() ? "net_webstatus_ConnectFailure" : "Unable to connect to the remote server";
    }
}
