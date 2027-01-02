// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included, and NetWasm's own for what wasi:tls lacks.

namespace System.Net.Security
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

        internal static string net_invalid_enum => UsingResourceKeys() ? "net_invalid_enum" :
            "The specified value is not valid in the '{0}' enumeration.";
        internal static string net_io_must_be_rw_stream => UsingResourceKeys() ? "net_io_must_be_rw_stream" :
            "The stream has to be read/write.";
        internal static string net_negotiate_NotSupported => UsingResourceKeys() ? "net_negotiate_NotSupported" :
            "NegotiateStream is not available on this NetWasm platform: there is no host Negotiate, NTLM or Kerberos backend.";
        internal static string net_ssl_NotSupported => UsingResourceKeys() ? "net_ssl_NotSupported" :
            "SslStream is not available on this NetWasm platform: there is no host TLS backend.";
        internal static string net_ssl_SupportSwitchedOff => UsingResourceKeys() ? "net_ssl_SupportSwitchedOff" :
            "SslStream is not available: this program was built with NetWasmTlsSupport set to false, for a host without wasi:tls.";
        internal static string net_ssl_server_NotSupported => UsingResourceKeys() ? "net_ssl_server_NotSupported" :
            "SslStream cannot authenticate as a server on this NetWasm platform: wasi:tls is client-only.";
        internal static string net_ssl_client_certificates_NotSupported => UsingResourceKeys() ? "net_ssl_client_certificates_NotSupported" :
            "SslStream cannot send client certificates on this NetWasm platform: wasi:tls has no client certificates.";
        internal static string net_ssl_revocation_NotSupported => UsingResourceKeys() ? "net_ssl_revocation_NotSupported" :
            "NetWasm cannot check whether a server's certificate has been revoked, because wasi:tls has no such option. Set CertificateRevocationCheckMode to NoCheck.";
        internal static string net_ssl_tls13_only_NotSupported => UsingResourceKeys() ? "net_ssl_tls13_only_NotSupported" :
            "NetWasm cannot refuse TLS 1.2, because wasi:tls has no such option. Allow both TLS 1.2 and TLS 1.3, or set EnabledSslProtocols to None.";
        internal static string net_ssl_null_encryption_NotSupported => UsingResourceKeys() ? "net_ssl_null_encryption_NotSupported" :
            "EncryptionPolicy.NoEncryption is not supported on this NetWasm platform.";
        internal static string net_noseek => UsingResourceKeys() ? "net_noseek" :
            "This stream does not support seek operations.";
        internal static string net_io_invalidnestedcall => UsingResourceKeys() ? "net_io_invalidnestedcall" :
            " This method may not be called when another {0} operation is pending.";
        internal static string net_ssl_io_already_shutdown => UsingResourceKeys() ? "net_ssl_io_already_shutdown" :
            "Write operations are not allowed after the channel was shutdown.";
        internal static string net_auth_reauth => UsingResourceKeys() ? "net_auth_reauth" :
            "This operation is not allowed on a security context that has already been authenticated.";
        internal static string net_conflicting_options => UsingResourceKeys() ? "net_conflicting_options" :
            "The '{0}' option was already set in the SslStream constructor.";
        internal static string net_io_read => UsingResourceKeys() ? "net_io_read" :
            "The read operation failed, see inner exception.";
        internal static string net_io_write => UsingResourceKeys() ? "net_io_write" :
            "The write operation failed, see inner exception.";
        internal static string net_io_decrypt => UsingResourceKeys() ? "net_io_decrypt" :
            "The decryption operation failed, see inner exception.";
        internal static string net_auth_SSPI => UsingResourceKeys() ? "net_auth_SSPI" :
            "Authentication failed, see inner exception.";
        internal static string net_ssl_io_cert_custom_validation => UsingResourceKeys() ? "net_ssl_io_cert_custom_validation" :
            "The remote certificate was rejected by the provided RemoteCertificateValidationCallback.";
        internal static string net_securityprotocolnotsupported => UsingResourceKeys() ? "net_securityprotocolnotsupported" :
            "The requested security protocol is not supported.";
        internal static string net_ssl_app_protocol_invalid => UsingResourceKeys() ? "net_ssl_app_protocol_invalid" :
            "The application protocol value is invalid.";
        internal static string net_auth_noauth => UsingResourceKeys() ? "net_auth_noauth" : "This operation is only allowed using a successfully authenticated context.";
        internal static string net_extprotection_not_supported => UsingResourceKeys() ? "net_extprotection_not_supported" : "Extended Protection is not supported on this platform.";
        internal static string net_log_listener_no_spn_cbt => UsingResourceKeys() ? "net_log_listener_no_spn_cbt" : "No service name check because the channel binding was already checked.";
        internal static string net_log_listener_no_spn_disabled => UsingResourceKeys() ? "net_log_listener_no_spn_disabled" : "No service name check because extended protection is disabled.";
        internal static string net_log_listener_no_spn_kerberos => UsingResourceKeys() ? "net_log_listener_no_spn_kerberos" : "No explicit service name check because Kerberos authentication already validates the service name.";
        internal static string net_log_listener_no_spn_whensupported => UsingResourceKeys() ? "net_log_listener_no_spn_whensupported" : "No service name check because the client did not provide a service name and the server was configured for PolicyEnforcement.WhenSupported.";
        internal static string net_log_listener_no_spns => UsingResourceKeys() ? "net_log_listener_no_spns" : "No service names could be determined from the registered prefixes. Specify an ExtendedProtectionPolicy object which contains an explicit list of service names.";
        internal static string net_log_listener_spn => UsingResourceKeys() ? "net_log_listener_spn" : "Client provided service name '{0}'.";
        internal static string net_log_listener_spn_failed => UsingResourceKeys() ? "net_log_listener_spn_failed" : "Service name check failed.";
        internal static string net_log_listener_spn_failed_always => UsingResourceKeys() ? "net_log_listener_spn_failed_always" : "Service name check failed because the client did not provide a service name and the server was configured for PolicyEnforcement.Always.";
        internal static string net_log_listener_spn_failed_dump => UsingResourceKeys() ? "net_log_listener_spn_failed_dump" : "Dumping acceptable service names:";
        internal static string net_log_listener_spn_failed_empty => UsingResourceKeys() ? "net_log_listener_spn_failed_empty" : "No acceptable service names were configured!";
        internal static string net_log_listener_spn_passed => UsingResourceKeys() ? "net_log_listener_spn_passed" : "Service name check succeeded.";
    }
}
