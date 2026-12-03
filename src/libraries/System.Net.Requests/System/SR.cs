// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Net.Requests and System.Net.WebClient use, from their Strings.resx at dotnet/runtime 811225a4, plus the NetWasm_ messages of NetWasm's adaptations.

namespace System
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

        internal static string CacheEntryNotFound => UsingResourceKeys() ? "CacheEntryNotFound" : "The request was aborted: The request cache-only policy does not allow a network request and the response is not found in cache.";
        internal static string net_MethodNotImplementedException => UsingResourceKeys() ? "net_MethodNotImplementedException" : "This method is not implemented by this class.";
        internal static string net_PropertyNotImplementedException => UsingResourceKeys() ? "net_PropertyNotImplementedException" : "This property is not implemented by this class.";
        internal static string net_PropertyNotSupportedException => UsingResourceKeys() ? "net_PropertyNotSupportedException" : "This property is not supported by this class.";
        internal static string net_WebHeaderInvalidCRLFChars => UsingResourceKeys() ? "net_WebHeaderInvalidCRLFChars" : "Specified value has invalid CRLF characters.";
        internal static string net_WebHeaderInvalidControlChars => UsingResourceKeys() ? "net_WebHeaderInvalidControlChars" : "Specified value has invalid Control characters.";
        internal static string net_WebHeaderInvalidHeaderChars => UsingResourceKeys() ? "net_WebHeaderInvalidHeaderChars" : "Specified value has invalid HTTP Header characters.";
        internal static string net_baddate => UsingResourceKeys() ? "net_baddate" : "The value of the date string in the header is invalid.";
        internal static string net_badmethod => UsingResourceKeys() ? "net_badmethod" : "Cannot set null or blank methods on request.";
        internal static string net_completed_result => UsingResourceKeys() ? "net_completed_result" : "This operation cannot be performed on a completed asynchronous result object.";
        internal static string net_connarg => UsingResourceKeys() ? "net_connarg" : "Keep-Alive and Close may not be set using this property.";
        internal static string net_fromto => UsingResourceKeys() ? "net_fromto" : "The From parameter cannot be greater than To.";
        internal static string net_ftp_no_defaultcreds => UsingResourceKeys() ? "net_ftp_no_defaultcreds" : "Default credentials are not supported on an FTP request.";
        internal static string net_ftp_no_newlines => UsingResourceKeys() ? "net_ftp_no_newlines" : "CR and LF characters are not allowed in FtpWebRequest inputs.";
        internal static string net_ftp_unsupported_method => UsingResourceKeys() ? "net_ftp_unsupported_method" : "This method is not supported.";
        internal static string net_ftpstatuscode_AccountNeeded => UsingResourceKeys() ? "net_ftpstatuscode_AccountNeeded" : "Need account for storing files";
        internal static string net_ftpstatuscode_ActionAbortedLocalProcessingError => UsingResourceKeys() ? "net_ftpstatuscode_ActionAbortedLocalProcessingError" : "Local error in processing";
        internal static string net_ftpstatuscode_ActionAbortedUnknownPageType => UsingResourceKeys() ? "net_ftpstatuscode_ActionAbortedUnknownPageType" : "Page type unknown";
        internal static string net_ftpstatuscode_ActionNotTakenFileUnavailable => UsingResourceKeys() ? "net_ftpstatuscode_ActionNotTakenFileUnavailable" : "File unavailable (e.g., file not found, no access)";
        internal static string net_ftpstatuscode_ActionNotTakenFileUnavailableOrBusy => UsingResourceKeys() ? "net_ftpstatuscode_ActionNotTakenFileUnavailableOrBusy" : "File unavailable (e.g., file busy)";
        internal static string net_ftpstatuscode_ActionNotTakenFilenameNotAllowed => UsingResourceKeys() ? "net_ftpstatuscode_ActionNotTakenFilenameNotAllowed" : "File name not allowed";
        internal static string net_ftpstatuscode_ActionNotTakenInsufficientSpace => UsingResourceKeys() ? "net_ftpstatuscode_ActionNotTakenInsufficientSpace" : "Insufficient storage space in system";
        internal static string net_ftpstatuscode_ArgumentSyntaxError => UsingResourceKeys() ? "net_ftpstatuscode_ArgumentSyntaxError" : "Syntax error in parameters or arguments";
        internal static string net_ftpstatuscode_BadCommandSequence => UsingResourceKeys() ? "net_ftpstatuscode_BadCommandSequence" : "Bad sequence of commands";
        internal static string net_ftpstatuscode_CantOpenData => UsingResourceKeys() ? "net_ftpstatuscode_CantOpenData" : "Can't open data connection";
        internal static string net_ftpstatuscode_CommandNotImplemented => UsingResourceKeys() ? "net_ftpstatuscode_CommandNotImplemented" : "Command not implemented";
        internal static string net_ftpstatuscode_CommandSyntaxError => UsingResourceKeys() ? "net_ftpstatuscode_CommandSyntaxError" : "Syntax error, command unrecognized";
        internal static string net_ftpstatuscode_ConnectionClosed => UsingResourceKeys() ? "net_ftpstatuscode_ConnectionClosed" : "Connection closed; transfer aborted";
        internal static string net_ftpstatuscode_FileActionAborted => UsingResourceKeys() ? "net_ftpstatuscode_FileActionAborted" : "Exceeded storage allocation (for current directory or data set)";
        internal static string net_ftpstatuscode_NotLoggedIn => UsingResourceKeys() ? "net_ftpstatuscode_NotLoggedIn" : "Not logged in";
        internal static string net_ftpstatuscode_ServiceNotAvailable => UsingResourceKeys() ? "net_ftpstatuscode_ServiceNotAvailable" : "Service not available, closing control connection.";
        internal static string net_invalid_enum => UsingResourceKeys() ? "net_invalid_enum" : "The specified value is not valid in the '{0}' enumeration.";
        internal static string net_invalid_host => UsingResourceKeys() ? "net_invalid_host" : "The specified value is not a valid Host header string.";
        internal static string net_io_invalidasyncresult => UsingResourceKeys() ? "net_io_invalidasyncresult" : "The IAsyncResult object was not returned from the corresponding asynchronous method on this class.";
        internal static string net_io_invalidendcall => UsingResourceKeys() ? "net_io_invalidendcall" : "{0} can only be called once for each asynchronous operation.";
        internal static string net_io_timeout_use_ge_zero => UsingResourceKeys() ? "net_io_timeout_use_ge_zero" : "Timeout can be only be set to 'System.Threading.Timeout.Infinite' or a value >= 0.";
        internal static string net_io_timeout_use_gt_zero => UsingResourceKeys() ? "net_io_timeout_use_gt_zero" : "Timeout can be only be set to 'System.Threading.Timeout.Infinite' or a value > 0.";
        internal static string net_needchunked => UsingResourceKeys() ? "net_needchunked" : "TransferEncoding requires the SendChunked property to be set to true.";
        internal static string net_no100 => UsingResourceKeys() ? "net_no100" : "100-Continue may not be set using this property.";
        internal static string net_nochunked => UsingResourceKeys() ? "net_nochunked" : "Chunked encoding must be set via the SendChunked property.";
        internal static string net_nottoken => UsingResourceKeys() ? "net_nottoken" : "The supplied string is not a valid HTTP token.";
        internal static string net_nouploadonget => UsingResourceKeys() ? "net_nouploadonget" : "Cannot send a content-body with this verb-type.";
        internal static string net_rangetoosmall => UsingResourceKeys() ? "net_rangetoosmall" : "The From or To parameter cannot be less than 0.";
        internal static string net_rangetype => UsingResourceKeys() ? "net_rangetype" : "A different range specifier has already been added to this request.";
        internal static string net_repcall => UsingResourceKeys() ? "net_repcall" : "Cannot re-call BeginGetRequestStream/BeginGetResponse while a previous call is still in progress.";
        internal static string net_reqaborted => UsingResourceKeys() ? "net_reqaborted" : "The request was aborted: The request was canceled.";
        internal static string net_reqsubmitted => UsingResourceKeys() ? "net_reqsubmitted" : "This operation cannot be performed after the request has been submitted.";
        internal static string net_requestaborted => UsingResourceKeys() ? "net_requestaborted" : "The request was aborted: {0}.";
        internal static string net_servererror => UsingResourceKeys() ? "net_servererror" : "The remote server returned an error: ({0}) {1}.";
        internal static string net_timeout => UsingResourceKeys() ? "net_timeout" : "The operation has timed out.";
        internal static string net_unknown_prefix => UsingResourceKeys() ? "net_unknown_prefix" : "The URI prefix is not recognized.";
        internal static string net_webclient => UsingResourceKeys() ? "net_webclient" : "An exception occurred during a WebClient request.";
        internal static string net_webclient_ContentType => UsingResourceKeys() ? "net_webclient_ContentType" : "The Content-Type header cannot be changed from its default value for this request.";
        internal static string net_webclient_Multipart => UsingResourceKeys() ? "net_webclient_Multipart" : "The Content-Type header cannot be set to a multipart type for this request.";
        internal static string net_webclient_invalid_baseaddress => UsingResourceKeys() ? "net_webclient_invalid_baseaddress" : "The specified value is not a valid base address.";
        internal static string net_webclient_no_concurrent_io_allowed => UsingResourceKeys() ? "net_webclient_no_concurrent_io_allowed" : "WebClient does not support concurrent I/O operations.";
        internal static string net_webstatus_MessageLengthLimitExceeded => UsingResourceKeys() ? "net_webstatus_MessageLengthLimitExceeded" : "The message length limit was exceeded";
        internal static string net_webstatus_Timeout => UsingResourceKeys() ? "net_webstatus_Timeout" : "The operation has timed out.";
        internal static string net_writestarted => UsingResourceKeys() ? "net_writestarted" : "This property cannot be set after writing has started.";
        internal static string net_wrongversion => UsingResourceKeys() ? "net_wrongversion" : "Only HTTP/1.0 and HTTP/1.1 version requests are currently supported.";
        internal static string NetWasm_HttpWebRequestBlockingUnsupported => UsingResourceKeys() ? "NetWasm_HttpWebRequestBlockingUnsupported" : "Waiting synchronously for an HttpWebRequest network operation is not supported on this platform; use the asynchronous methods.";
        internal static string NetWasm_HttpWebRequestOptionUnsupported => UsingResourceKeys() ? "NetWasm_HttpWebRequestOptionUnsupported" : "The HttpWebRequest setting '{0}' is not supported by this platform's HTTP transport.";
        internal static string net_securityprotocolnotsupported => UsingResourceKeys() ? "net_securityprotocolnotsupported" : "The requested security protocol is not supported.";
        internal static string net_ftp_protocolerror => UsingResourceKeys() ? "net_ftp_protocolerror" : "The underlying connection was closed: The server committed a protocol violation";
        internal static string net_ftp_receivefailure => UsingResourceKeys() ? "net_ftp_receivefailure" : "The underlying connection was closed: An unexpected error occurred on a receive";
        internal static string net_ftp_response_too_large => UsingResourceKeys() ? "net_ftp_response_too_large" : "The FTP response exceeded the maximum allowed length of {0} characters.";
        internal static string net_ftp_servererror => UsingResourceKeys() ? "net_ftp_servererror" : "The remote server returned an error: {0}.";
        internal static string net_InvalidStatusCode => UsingResourceKeys() ? "net_InvalidStatusCode" : "The server returned a status code outside the valid range of 100-599.";
        internal static string net_ftp_active_address_different => UsingResourceKeys() ? "net_ftp_active_address_different" : "The data connection was made from an address that is different than the address to which the FTP connection was made.";
        internal static string net_ftp_invalid_response_filename => UsingResourceKeys() ? "net_ftp_invalid_response_filename" : "The server returned the filename ({0}) which is not valid.";
        internal static string net_ftp_invalid_status_response => UsingResourceKeys() ? "net_ftp_invalid_status_response" : "The status response ({0}) is not expected in response to '{1}' command.";
        internal static string net_ftp_invalid_uri => UsingResourceKeys() ? "net_ftp_invalid_uri" : "The requested URI is invalid for this FTP command.";
        internal static string net_ftp_response_invalid_format => UsingResourceKeys() ? "net_ftp_response_invalid_format" : "The response string '{0}' has invalid format.";
        internal static string net_ftp_server_failed_passive => UsingResourceKeys() ? "net_ftp_server_failed_passive" : "The server failed the passive mode request with status response ({0}).";
        internal static string net_webstatus_ConnectFailure => UsingResourceKeys() ? "net_webstatus_ConnectFailure" : "Unable to connect to the remote server";
        internal static string net_webstatus_NameResolutionFailure => UsingResourceKeys() ? "net_webstatus_NameResolutionFailure" : "The remote name could not be resolved";
    }
}
