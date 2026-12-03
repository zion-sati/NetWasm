// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Net.Mail uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Net.Mail's Strings.resx at that commit.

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

        internal static string MailBase64InvalidCharacter => UsingResourceKeys() ? "MailBase64InvalidCharacter" : "An invalid character was found in the Base-64 stream.";
        internal static string MailHeaderFieldInvalidCharacter => UsingResourceKeys() ? "MailHeaderFieldInvalidCharacter" : "An invalid character was found in the mail header: '{0}'.";
        internal static string ReadNotSupported => UsingResourceKeys() ? "ReadNotSupported" : "Reading is not supported on this stream.";
        internal static string SeekNotSupported => UsingResourceKeys() ? "SeekNotSupported" : "Seeking is not supported on this stream.";
        internal static string WriteNotSupported => UsingResourceKeys() ? "WriteNotSupported" : "Writing is not supported on this stream.";
        internal static string MailHeaderInvalidCID => UsingResourceKeys() ? "MailHeaderInvalidCID" : "The ContentID cannot contain a '<' or '>' character.";
        internal static string MediaTypeInvalid => UsingResourceKeys() ? "MediaTypeInvalid" : "The specified media type is invalid.";
        internal static string MailAddressInvalidFormat => UsingResourceKeys() ? "MailAddressInvalidFormat" : "The specified string is not in the form required for an e-mail address.";
        internal static string SmtpInvalidHostName => UsingResourceKeys() ? "SmtpInvalidHostName" : "The address has an invalid host name: {0}.";
        internal static string SmtpNonAsciiUserNotSupported => UsingResourceKeys() ? "SmtpNonAsciiUserNotSupported" : "The client or server is only configured for E-mail addresses with ASCII local-parts: {0}.";
        internal static string InvalidHeaderName => UsingResourceKeys() ? "InvalidHeaderName" : "An invalid character was found in header name.";
        internal static string MailHeaderFieldMalformedHeader => UsingResourceKeys() ? "MailHeaderFieldMalformedHeader" : "The mail header is malformed.";
        internal static string MailSubjectInvalidFormat => UsingResourceKeys() ? "MailSubjectInvalidFormat" : "The specified string is not in the form required for a subject.";
        internal static string MailServerResponse => UsingResourceKeys() ? "MailServerResponse" : "The server response was: {0}";
        internal static string SmtpBadCommandSequence => UsingResourceKeys() ? "SmtpBadCommandSequence" : "Bad sequence of commands.";
        internal static string SmtpCannotVerifyUserWillAttemptDelivery => UsingResourceKeys() ? "SmtpCannotVerifyUserWillAttemptDelivery" : "Cannot verify user, but will attempt delivery.";
        internal static string SmtpClientNotPermitted => UsingResourceKeys() ? "SmtpClientNotPermitted" : "Client does not have permission to submit mail to this server.";
        internal static string SmtpCommandNotImplemented => UsingResourceKeys() ? "SmtpCommandNotImplemented" : "Command not implemented.";
        internal static string SmtpCommandParameterNotImplemented => UsingResourceKeys() ? "SmtpCommandParameterNotImplemented" : "Command parameter not implemented.";
        internal static string SmtpCommandUnrecognized => UsingResourceKeys() ? "SmtpCommandUnrecognized" : "Syntax error, command unrecognized.";
        internal static string SmtpExceededStorageAllocation => UsingResourceKeys() ? "SmtpExceededStorageAllocation" : "Exceeded storage allocation.";
        internal static string SmtpGeneralFailure => UsingResourceKeys() ? "SmtpGeneralFailure" : "General failure.";
        internal static string SmtpHelpMessage => UsingResourceKeys() ? "SmtpHelpMessage" : "Help message.";
        internal static string SmtpInsufficientStorage => UsingResourceKeys() ? "SmtpInsufficientStorage" : "Insufficient system storage.";
        internal static string SmtpLocalErrorInProcessing => UsingResourceKeys() ? "SmtpLocalErrorInProcessing" : "Error in processing.";
        internal static string SmtpMailboxBusy => UsingResourceKeys() ? "SmtpMailboxBusy" : "Mailbox unavailable.";
        internal static string SmtpMailboxNameNotAllowed => UsingResourceKeys() ? "SmtpMailboxNameNotAllowed" : "Mailbox name not allowed.";
        internal static string SmtpMailboxUnavailable => UsingResourceKeys() ? "SmtpMailboxUnavailable" : "Mailbox unavailable.";
        internal static string SmtpMustIssueStartTlsFirst => UsingResourceKeys() ? "SmtpMustIssueStartTlsFirst" : "The SMTP server requires a secure connection or the client was not authenticated.";
        internal static string SmtpOK => UsingResourceKeys() ? "SmtpOK" : "Completed.";
        internal static string SmtpServiceClosingTransmissionChannel => UsingResourceKeys() ? "SmtpServiceClosingTransmissionChannel" : "Service closing transmission channel.";
        internal static string SmtpServiceNotAvailable => UsingResourceKeys() ? "SmtpServiceNotAvailable" : "Service not available, closing transmission channel.";
        internal static string SmtpServiceReady => UsingResourceKeys() ? "SmtpServiceReady" : "Service ready.";
        internal static string SmtpStartMailInput => UsingResourceKeys() ? "SmtpStartMailInput" : "Start mail input; end with <CRLF>.<CRLF>.";
        internal static string SmtpSyntaxError => UsingResourceKeys() ? "SmtpSyntaxError" : "Syntax error in parameters or arguments.";
        internal static string SmtpSystemStatus => UsingResourceKeys() ? "SmtpSystemStatus" : "System status, or system help reply.";
        internal static string SmtpTransactionFailed => UsingResourceKeys() ? "SmtpTransactionFailed" : "Transaction failed.";
        internal static string SmtpUnknownStatusCode => UsingResourceKeys() ? "SmtpUnknownStatusCode" : "Unknown SMTP status code.";
        internal static string SmtpUserNotLocalTryAlternatePath => UsingResourceKeys() ? "SmtpUserNotLocalTryAlternatePath" : "User not local; please try a different path.";
        internal static string SmtpUserNotLocalWillForward => UsingResourceKeys() ? "SmtpUserNotLocalWillForward" : "User not local; will forward to specified path.";
        internal static string SmtpAllRecipientsFailed => UsingResourceKeys() ? "SmtpAllRecipientsFailed" : "Unable to send to all recipients.";
        internal static string SmtpRecipientFailed => UsingResourceKeys() ? "SmtpRecipientFailed" : "Unable to send to a recipient.";
        internal static string MailWriterIsInContent => UsingResourceKeys() ? "MailWriterIsInContent" : "This operation cannot be performed while in content.";
        internal static string ContentDispositionInvalid => UsingResourceKeys() ? "ContentDispositionInvalid" : "The specified content disposition is invalid.";
        internal static string ContentTypeInvalid => UsingResourceKeys() ? "ContentTypeInvalid" : "The specified content type is invalid.";
        internal static string MimePartCantResetStream => UsingResourceKeys() ? "MimePartCantResetStream" : "One of the streams has already been used and can't be reset to the origin.";
        internal static string MimeTransferEncodingNotSupported => UsingResourceKeys() ? "MimeTransferEncodingNotSupported" : "The MIME transfer encoding '{0}' is not supported.";
        internal static string InvalidHexDigit => UsingResourceKeys() ? "InvalidHexDigit" : "Invalid hex digit '{0}'.";
        internal static string MailDateInvalidFormat => UsingResourceKeys() ? "MailDateInvalidFormat" : "The date is in an invalid format.";
        internal static string MailCollectionIsReadOnly => UsingResourceKeys() ? "MailCollectionIsReadOnly" : "The collection is read-only.";
        internal static string InvalidPort => UsingResourceKeys() ? "InvalidPort" : "The specified port is invalid. The port must be greater than 0.";
        internal static string SmtpFromRequired => UsingResourceKeys() ? "SmtpFromRequired" : "A from address must be specified.";
        internal static string SmtpGetIisPickupDirectoryNotSupported => UsingResourceKeys() ? "SmtpGetIisPickupDirectoryNotSupported" : "IIS delivery is not supported.";
        internal static string SmtpInvalidOperationDuringSend => UsingResourceKeys() ? "SmtpInvalidOperationDuringSend" : "This operation cannot be performed while a message is being sent.";
        internal static string SmtpNeedAbsolutePickupDirectory => UsingResourceKeys() ? "SmtpNeedAbsolutePickupDirectory" : "Only absolute directories are allowed for pickup directory.";
        internal static string SmtpPickupDirectoryDoesnotSupportSsl => UsingResourceKeys() ? "SmtpPickupDirectoryDoesnotSupportSsl" : "SSL must not be enabled for pickup-directory delivery methods.";
        internal static string SmtpRecipientRequired => UsingResourceKeys() ? "SmtpRecipientRequired" : "A recipient must be specified.";
        internal static string SmtpSendMailFailure => UsingResourceKeys() ? "SmtpSendMailFailure" : "Failure sending mail.";
        internal static string UnspecifiedHost => UsingResourceKeys() ? "UnspecifiedHost" : "The SMTP host was not specified.";
        internal static string net_inasync => UsingResourceKeys() ? "net_inasync" : "An asynchronous call is already in progress. It must be completed or canceled before you can call this method.";
        internal static string net_timeout => UsingResourceKeys() ? "net_timeout" : "The operation has timed out.";
        internal static string SmtpAuthResponseInvalid => UsingResourceKeys() ? "SmtpAuthResponseInvalid" : "The server returned an invalid response in the authentication handshake.";
        internal static string SmtpDataStreamOpen => UsingResourceKeys() ? "SmtpDataStreamOpen" : "Data stream is still open.";
        internal static string SmtpEhloResponseInvalid => UsingResourceKeys() ? "SmtpEhloResponseInvalid" : "The server returned an invalid response to the EHLO command.";
        internal static string net_webstatus_ServerProtocolViolation => UsingResourceKeys() ? "net_webstatus_ServerProtocolViolation" : "The server committed a protocol violation.";
        internal static string MailServerDoesNotSupportStartTls => UsingResourceKeys() ? "MailServerDoesNotSupportStartTls" : "Server does not support secure connections.";
        internal static string SmtpAlreadyConnected => UsingResourceKeys() ? "SmtpAlreadyConnected" : "Already connected.";
        internal static string SmtpAuthenticationFailed => UsingResourceKeys() ? "SmtpAuthenticationFailed" : "Authentication failed.";
        internal static string SmtpInvalidResponse => UsingResourceKeys() ? "SmtpInvalidResponse" : "Smtp server returned an invalid response.";
        internal static string net_io_connectionclosed => UsingResourceKeys() ? "net_io_connectionclosed" : "The connection was closed";
        internal static string net_io_readfailure => UsingResourceKeys() ? "net_io_readfailure" : "Unable to read data from the transport connection: {0}.";
    }
}
