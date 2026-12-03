// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Security.Cryptography uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.Security.Cryptography's Strings.resx at that commit.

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

        internal static string Arg_CryptographyException => UsingResourceKeys() ? "Arg_CryptographyException" : "Error occurred during a cryptographic operation.";
        internal static string Arg_EmptyCollection => UsingResourceKeys() ? "Arg_EmptyCollection" : "Collection may not be empty.";
        internal static string Arg_EmptyOrNullArray => UsingResourceKeys() ? "Arg_EmptyOrNullArray" : "Array may not be empty or null.";
        internal static string Arg_EmptyOrNullString => UsingResourceKeys() ? "Arg_EmptyOrNullString" : "String cannot be empty or null.";
        internal static string Arg_EmptyOrNullString_Named => UsingResourceKeys() ? "Arg_EmptyOrNullString_Named" : "The `{0}` string cannot be empty or null.";
        internal static string Arg_EmptySpan => UsingResourceKeys() ? "Arg_EmptySpan" : "Span may not be empty.";
        internal static string Arg_EnumIllegalVal => UsingResourceKeys() ? "Arg_EnumIllegalVal" : "Illegal enum value: {0}.";
        internal static string Arg_InvalidHandle => UsingResourceKeys() ? "Arg_InvalidHandle" : "Invalid handle.";
        internal static string Arg_InvalidType => UsingResourceKeys() ? "Arg_InvalidType" : "Invalid type.";
        internal static string Arg_RankMultiDimNotSupported => UsingResourceKeys() ? "Arg_RankMultiDimNotSupported" : "Only single dimensional arrays are supported for the requested action.";
        internal static string ArgumentOutOfRange_Generic_MustBeNonNegativeNonZero => UsingResourceKeys() ? "ArgumentOutOfRange_Generic_MustBeNonNegativeNonZero" : "{0} ('{1}') must be a non-negative and non-zero value.";
        internal static string ArgumentOutOfRange_IndexMustBeLess => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string ArgumentOutOfRange_NeedNonNegNum => UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" : "Non-negative number required.";
        internal static string Argument_BitsMustBeWholeBytes => UsingResourceKeys() ? "Argument_BitsMustBeWholeBytes" : "The value specified in bits must be a whole number of bytes.";
        internal static string Argument_DestinationImprecise => UsingResourceKeys() ? "Argument_DestinationImprecise" : "Destination must be exactly {0} bytes.";
        internal static string Argument_DestinationTooShort => UsingResourceKeys() ? "Argument_DestinationTooShort" : "Destination is too short.";
        internal static string Argument_EmptyString => UsingResourceKeys() ? "Argument_EmptyString" : "The value cannot be an empty string.";
        internal static string Argument_HashImprecise => UsingResourceKeys() ? "Argument_HashImprecise" : "Hash must be exactly {0} bytes.";
        internal static string Argument_InvalidFlag => UsingResourceKeys() ? "Argument_InvalidFlag" : "Value of flags is invalid.";
        internal static string Argument_InvalidOffLen => UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string Argument_InvalidOidValue => UsingResourceKeys() ? "Argument_InvalidOidValue" : "The OID value was invalid.";
        internal static string Argument_InvalidValue => UsingResourceKeys() ? "Argument_InvalidValue" : "Value was invalid.";
        internal static string Argument_PasswordNullChars => UsingResourceKeys() ? "Argument_PasswordNullChars" : "The password contains a Unicode 'NULL' character, which is not permitted.";
        internal static string Argument_PemEncoding_EncodedSizeTooLarge => UsingResourceKeys() ? "Argument_PemEncoding_EncodedSizeTooLarge" : "The encoded PEM size is too large to represent as a signed 32-bit integer.";
        internal static string Argument_PemEncoding_InvalidLabel => UsingResourceKeys() ? "Argument_PemEncoding_InvalidLabel" : "The specified label is not valid.";
        internal static string Argument_PemEncoding_NoPemFound => UsingResourceKeys() ? "Argument_PemEncoding_NoPemFound" : "No PEM encoded data found.";
        internal static string Argument_PemImport_AmbiguousPem => UsingResourceKeys() ? "Argument_PemImport_AmbiguousPem" : "The input contains multiple keys, but only one key can be imported.";
        internal static string Argument_PemImport_EncryptedPem => UsingResourceKeys() ? "Argument_PemImport_EncryptedPem" : "An encrypted key was found, but no password was provided. Use ImportFromEncryptedPem to import this key.";
        internal static string Argument_PemImport_NoPemFound => UsingResourceKeys() ? "Argument_PemImport_NoPemFound" : "No supported key formats were found. Check that the input represents the contents of a PEM-encoded key file, not the path to such a file.";
        internal static string Argument_StreamNotReadable => UsingResourceKeys() ? "Argument_StreamNotReadable" : "Stream was not readable.";
        internal static string Argument_StreamNotWritable => UsingResourceKeys() ? "Argument_StreamNotWritable" : "Stream was not writable.";
        internal static string Argument_Thumbprint_Invalid => UsingResourceKeys() ? "Argument_Thumbprint_Invalid" : "The supplied thumbprint is not a valid hex-encoded digest.";
        internal static string Chain_NoPolicyMatch => UsingResourceKeys() ? "Chain_NoPolicyMatch" : "The certificate has invalid policy.";
        internal static string CryptoConfigNotSupported => UsingResourceKeys() ? "CryptoConfigNotSupported" : "Accessing a hash algorithm by manipulating the HashName property is not supported on this platform. Instead, you must instantiate one of the supplied subtypes (such as HMACSHA1.)";
        internal static string Cryptography_AlgKdfRequiresChars => UsingResourceKeys() ? "Cryptography_AlgKdfRequiresChars" : "The KDF for algorithm '{0}' requires a char-based password input.";
        internal static string Cryptography_AlgorithmNotSupported => UsingResourceKeys() ? "Cryptography_AlgorithmNotSupported" : "Algorithm '{0}' is not supported on this platform.";
        internal static string Cryptography_ArgECDHKeySizeMismatch => UsingResourceKeys() ? "Cryptography_ArgECDHKeySizeMismatch" : "The keys from both parties must be the same size to generate a secret agreement.";
        internal static string Cryptography_AuthTagMismatch => UsingResourceKeys() ? "Cryptography_AuthTagMismatch" : "The computed authentication tag did not match the input authentication tag.";
        internal static string Cryptography_CAPI_Required => UsingResourceKeys() ? "Cryptography_CAPI_Required" : "'{0}' requires Windows Cryptographic API (CAPI), which is not available on this platform.";
        internal static string Cryptography_CSP_NoPrivateKey => UsingResourceKeys() ? "Cryptography_CSP_NoPrivateKey" : "Object contains only the public half of a key pair. A private key must also be provided.";
        internal static string Cryptography_CertReq_AlgorithmMustMatch => UsingResourceKeys() ? "Cryptography_CertReq_AlgorithmMustMatch" : "The issuer certificate public key algorithm ({0}) does not match the value for this certificate request ({1}), use the X509SignatureGenerator overload.";
        internal static string Cryptography_CertReq_BasicConstraintsRequired => UsingResourceKeys() ? "Cryptography_CertReq_BasicConstraintsRequired" : "The issuer certificate does not have a Basic Constraints extension.";
        internal static string Cryptography_CertReq_DatesReversed => UsingResourceKeys() ? "Cryptography_CertReq_DatesReversed" : "The provided notBefore value is later than the notAfter value.";
        internal static string Cryptography_CertReq_DuplicateExtension => UsingResourceKeys() ? "Cryptography_CertReq_DuplicateExtension" : "An X509Extension with OID '{0}' has already been specified.";
        internal static string Cryptography_CertReq_ExtensionRequestInOtherAttributes => UsingResourceKeys() ? "Cryptography_CertReq_ExtensionRequestInOtherAttributes" : "The OtherRequestAttributes collection contains a PKCS#9 Extension Request Attribute. This attribute cannot be manually specified, it is generated via the CertificateExtensions property.";
        internal static string Cryptography_CertReq_IssuerBasicConstraintsInvalid => UsingResourceKeys() ? "Cryptography_CertReq_IssuerBasicConstraintsInvalid" : "The issuer certificate does not have an appropriate value for the Basic Constraints extension.";
        internal static string Cryptography_CertReq_IssuerKeyUsageInvalid => UsingResourceKeys() ? "Cryptography_CertReq_IssuerKeyUsageInvalid" : "The issuer certificate's Key Usage extension is present but does not contain the KeyCertSign flag.";
        internal static string Cryptography_CertReq_IssuerRequiresPrivateKey => UsingResourceKeys() ? "Cryptography_CertReq_IssuerRequiresPrivateKey" : "The provided issuer certificate does not have an associated private key.";
        internal static string Cryptography_CertReq_MissingOidInCollection => UsingResourceKeys() ? "Cryptography_CertReq_MissingOidInCollection" : "The collection in the '{0}' property contains a value that has a null Oid value.";
        internal static string Cryptography_CertReq_NoHashAlgorithmProvided => UsingResourceKeys() ? "Cryptography_CertReq_NoHashAlgorithmProvided" : "The intended signature algorithm requires a HashAlgorithmName, but one was not provided when building the CertificateRequest object.";
        internal static string Cryptography_CertReq_NoKeyProvided => UsingResourceKeys() ? "Cryptography_CertReq_NoKeyProvided" : "This method cannot be used since no signing key was provided via a constructor, use an overload accepting an X509SignatureGenerator instead.";
        internal static string Cryptography_CertReq_NotAfterNotNested => UsingResourceKeys() ? "Cryptography_CertReq_NotAfterNotNested" : "The requested notAfter value ({0}) is later than issuerCertificate.NotAfter ({1}).";
        internal static string Cryptography_CertReq_NotBeforeNotNested => UsingResourceKeys() ? "Cryptography_CertReq_NotBeforeNotNested" : "The requested notBefore value ({0}) is earlier than issuerCertificate.NotBefore ({1}).";
        internal static string Cryptography_CertReq_NullValueInCollection => UsingResourceKeys() ? "Cryptography_CertReq_NullValueInCollection" : "The collection in the '{0}' property contains a null value.";
        internal static string Cryptography_CertReq_RSAPaddingRequired => UsingResourceKeys() ? "Cryptography_CertReq_RSAPaddingRequired" : "The issuer certificate uses an RSA key but no RSASignaturePadding was provided to a constructor. If one cannot be provided, use the X509SignatureGenerator overload.";
        internal static string Cryptography_Cert_AlreadyHasPrivateKey => UsingResourceKeys() ? "Cryptography_Cert_AlreadyHasPrivateKey" : "The certificate already has an associated private key.";
        internal static string Cryptography_CipherModeFeedbackNotSupported => UsingResourceKeys() ? "Cryptography_CipherModeFeedbackNotSupported" : "The specified feedback size '{0}' for CipherMode '{1}' is not supported.";
        internal static string Cryptography_CipherModeNotSupported => UsingResourceKeys() ? "Cryptography_CipherModeNotSupported" : "The specified CipherMode '{0}' is not supported.";
        internal static string Cryptography_Cms_UnknownAlgorithm => UsingResourceKeys() ? "Cryptography_Cms_UnknownAlgorithm" : "Unknown algorithm '{0}'.";
        internal static string Cryptography_ConcurrentUseNotSupported => UsingResourceKeys() ? "Cryptography_ConcurrentUseNotSupported" : "Concurrent operations from multiple threads on this type are not supported.";
        internal static string Cryptography_Config_EncodedOIDError => UsingResourceKeys() ? "Cryptography_Config_EncodedOIDError" : "Encoded OID length is too large (greater than 0x7f bytes).";
        internal static string Cryptography_CryptoStream_FlushFinalBlockTwice => UsingResourceKeys() ? "Cryptography_CryptoStream_FlushFinalBlockTwice" : "FlushFinalBlock() method was called twice on a CryptoStream. It can only be called once.";
        internal static string Cryptography_CurveNotSupported => UsingResourceKeys() ? "Cryptography_CurveNotSupported" : "The specified curve '{0}' or its parameters are not valid for this platform.";
        internal static string Cryptography_CustomTrustCertsInSystemMode => UsingResourceKeys() ? "Cryptography_CustomTrustCertsInSystemMode" : "Custom trust certificates were provided while in System trust mode.";
        internal static string Cryptography_DefaultAlgorithm_NotSupported => UsingResourceKeys() ? "Cryptography_DefaultAlgorithm_NotSupported" : "This platform does not allow the automatic selection of an algorithm.";
        internal static string Cryptography_Der_Invalid_Encoding => UsingResourceKeys() ? "Cryptography_Der_Invalid_Encoding" : "ASN1 corrupted data.";
        internal static string Cryptography_ECC_NamedCurvesOnly => UsingResourceKeys() ? "Cryptography_ECC_NamedCurvesOnly" : "Only named curves are supported on this platform.";
        internal static string Cryptography_ECXmlSerializationFormatRequired => UsingResourceKeys() ? "Cryptography_ECXmlSerializationFormatRequired" : "XML serialization of an elliptic curve key requires using an overload which specifies the XML format to be used.";
        internal static string Cryptography_EncryptedIncorrectLength => UsingResourceKeys() ? "Cryptography_EncryptedIncorrectLength" : "{0} unexpectedly produced a ciphertext with the incorrect length.";
        internal static string Cryptography_EnginesNotSupported => UsingResourceKeys() ? "Cryptography_EnginesNotSupported" : "OpenSSL ENGINE is not available on this platform.";
        internal static string Cryptography_ExceedKdfExtractLimit => UsingResourceKeys() ? "Cryptography_ExceedKdfExtractLimit" : "The total number of bytes extracted cannot exceed UInt32.MaxValue * hash length.";
        internal static string Cryptography_FileStatusError => UsingResourceKeys() ? "Cryptography_FileStatusError" : "Unable to get file status.";
        internal static string Cryptography_FormatterMissingAlgorithm => UsingResourceKeys() ? "Cryptography_FormatterMissingAlgorithm" : "No hash algorithm has been associated with this formatter object, assign one via the SetHashAlgorithm method.";
        internal static string Cryptography_FormatterMissingKey => UsingResourceKeys() ? "Cryptography_FormatterMissingKey" : "No asymmetric key object has been associated with this formatter object, assign one via the SetKey method.";
        internal static string Cryptography_FromXmlParseError => UsingResourceKeys() ? "Cryptography_FromXmlParseError" : "The provided XML could not be read.";
        internal static string Cryptography_HashAlgorithmNameNullOrEmpty => UsingResourceKeys() ? "Cryptography_HashAlgorithmNameNullOrEmpty" : "The hash algorithm name cannot be null or empty.";
        internal static string Cryptography_HashLengthMismatch => UsingResourceKeys() ? "Cryptography_HashLengthMismatch" : "The specified hash is not a valid size for this hash algorithm.";
        internal static string Cryptography_HashNotYetFinalized => UsingResourceKeys() ? "Cryptography_HashNotYetFinalized" : "Hash must be finalized before the hash value is retrieved.";
        internal static string Cryptography_IncorrectTagLength => UsingResourceKeys() ? "Cryptography_IncorrectTagLength" : "The size of the specified tag does not match the expected size of {0}.";
        internal static string Cryptography_InvalidBlockSize => UsingResourceKeys() ? "Cryptography_InvalidBlockSize" : "Specified block size is not valid for this algorithm.";
        internal static string Cryptography_InvalidCipherMode => UsingResourceKeys() ? "Cryptography_InvalidCipherMode" : "Specified cipher mode is not valid for this algorithm.";
        internal static string Cryptography_InvalidContextHandle => UsingResourceKeys() ? "Cryptography_InvalidContextHandle" : "The chain context handle is invalid.";
        internal static string Cryptography_InvalidCurveKeyParameters => UsingResourceKeys() ? "Cryptography_InvalidCurveKeyParameters" : "The specified key parameters are not valid. Q.X and Q.Y, or D, must be specified. Q.X, Q.Y must be the same length. If D is specified it must be the same length as Q.X and Q.Y if also specified for named curves or the same length as Order for explicit curves.";
        internal static string Cryptography_InvalidCurveOid => UsingResourceKeys() ? "Cryptography_InvalidCurveOid" : "The specified Oid ({0}) is not valid. The Oid.FriendlyName or Oid.Value property must be set.";
        internal static string Cryptography_InvalidDirectoryPermissions => UsingResourceKeys() ? "Cryptography_InvalidDirectoryPermissions" : "Invalid directory permissions. The directory '{0}' must be readable, writable and executable by the owner.";
        internal static string Cryptography_InvalidDsaParameters_MismatchedPGY => UsingResourceKeys() ? "Cryptography_InvalidDsaParameters_MismatchedPGY" : "The specified DSA parameters are not valid; P, G and Y must be the same length (the key size).";
        internal static string Cryptography_InvalidDsaParameters_MismatchedPJ => UsingResourceKeys() ? "Cryptography_InvalidDsaParameters_MismatchedPJ" : "The specified DSA parameters are not valid; J (if present) must be shorter than P.";
        internal static string Cryptography_InvalidDsaParameters_MismatchedQX => UsingResourceKeys() ? "Cryptography_InvalidDsaParameters_MismatchedQX" : "The specified DSA parameters are not valid; Q and X (if present) must be the same length.";
        internal static string Cryptography_InvalidDsaParameters_MissingFields => UsingResourceKeys() ? "Cryptography_InvalidDsaParameters_MissingFields" : "The specified DSA parameters are not valid; P, Q, G and Y are all required.";
        internal static string Cryptography_InvalidECCharacteristic2Curve => UsingResourceKeys() ? "Cryptography_InvalidECCharacteristic2Curve" : "The specified Characteristic2 curve parameters are not valid. Polynomial, A, B, G.X, G.Y, and Order are required. A, B, G.X, G.Y must be the same length, and the same length as Q.X, Q.Y and D if those are specified. Cofactor is required. Seed and Hash are optional. Other parameters are not allowed.";
        internal static string Cryptography_InvalidECNamedCurve => UsingResourceKeys() ? "Cryptography_InvalidECNamedCurve" : "The specified named curve parameters are not valid. Only the Oid parameter must be set.";
        internal static string Cryptography_InvalidECPrimeCurve => UsingResourceKeys() ? "Cryptography_InvalidECPrimeCurve" : "The specified prime curve parameters are not valid. Prime, A, B, G.X, G.Y and Order are required and must be the same length, and the same length as Q.X, Q.Y and D if those are specified. Cofactor is required. Seed and Hash are optional. Other parameters are not allowed.";
        internal static string Cryptography_InvalidFeedbackSize => UsingResourceKeys() ? "Cryptography_InvalidFeedbackSize" : "Specified feedback size is not valid for this algorithm.";
        internal static string Cryptography_InvalidFilePermissions => UsingResourceKeys() ? "Cryptography_InvalidFilePermissions" : "Invalid file permissions. The file '{0}' must readable and writable by the current owner and by no one else, and the permissions could not be changed to meet that criteria.";
        internal static string Cryptography_InvalidFromXmlString => UsingResourceKeys() ? "Cryptography_InvalidFromXmlString" : "Input string does not contain a valid encoding of the '{0}' '{1}' parameter.";
        internal static string Cryptography_InvalidHandle => UsingResourceKeys() ? "Cryptography_InvalidHandle" : "{0} is an invalid handle.";
        internal static string Cryptography_InvalidHashAlgorithmOid => UsingResourceKeys() ? "Cryptography_InvalidHashAlgorithmOid" : "The specified OID ({0}) does not represent a known hash algorithm.";
        internal static string Cryptography_InvalidHashSize => UsingResourceKeys() ? "Cryptography_InvalidHashSize" : "{0} algorithm hash size is {1} bytes.";
        internal static string Cryptography_InvalidIVSize => UsingResourceKeys() ? "Cryptography_InvalidIVSize" : "Specified initialization vector (IV) does not match the block size for this algorithm.";
        internal static string Cryptography_InvalidKeySize => UsingResourceKeys() ? "Cryptography_InvalidKeySize" : "Specified key is not a valid size for this algorithm.";
        internal static string Cryptography_InvalidKey_SemiWeak => UsingResourceKeys() ? "Cryptography_InvalidKey_SemiWeak" : "Specified key is a known semi-weak key for '{0}' and cannot be used.";
        internal static string Cryptography_InvalidKey_Weak => UsingResourceKeys() ? "Cryptography_InvalidKey_Weak" : "Specified key is a known weak key for '{0}' and cannot be used.";
        internal static string Cryptography_InvalidNonceLength => UsingResourceKeys() ? "Cryptography_InvalidNonceLength" : "The specified nonce is not a valid size for this algorithm.";
        internal static string Cryptography_InvalidOID => UsingResourceKeys() ? "Cryptography_InvalidOID" : "Object identifier (OID) is unknown.";
        internal static string Cryptography_InvalidOperation => UsingResourceKeys() ? "Cryptography_InvalidOperation" : "This operation is not supported for this class.";
        internal static string Cryptography_InvalidPadding => UsingResourceKeys() ? "Cryptography_InvalidPadding" : "Padding is invalid and cannot be removed.";
        internal static string Cryptography_InvalidPaddingMode => UsingResourceKeys() ? "Cryptography_InvalidPaddingMode" : "Specified padding mode is not valid for this algorithm.";
        internal static string Cryptography_InvalidRsaParameters => UsingResourceKeys() ? "Cryptography_InvalidRsaParameters" : "The specified RSA parameters are not valid. Exponent and Modulus are required. If D is present, it must have the same length as Modulus. If D is present, P, Q, DP, DQ, and InverseQ are required and must have half the length of Modulus, rounded up, otherwise they must be omitted.";
        internal static string Cryptography_InvalidTagLength => UsingResourceKeys() ? "Cryptography_InvalidTagLength" : "The specified tag is not a valid size for this algorithm.";
        internal static string Cryptography_InvalidTrustCertificate => UsingResourceKeys() ? "Cryptography_InvalidTrustCertificate" : "A null or disposed certificate was present in CustomTrustStore.";
        internal static string Cryptography_Invalid_IA5String => UsingResourceKeys() ? "Cryptography_Invalid_IA5String" : "The string contains a character not in the 7 bit ASCII character set.";
        internal static string Cryptography_Invalid_X500Name => UsingResourceKeys() ? "Cryptography_Invalid_X500Name" : "The string contains an invalid X500 name attribute key, oid, value or delimiter.";
        internal static string Cryptography_KeyWrap_Ciphertext_InvalidLength => UsingResourceKeys() ? "Cryptography_KeyWrap_Ciphertext_InvalidLength" : "The ciphertext is not a valid length for the Key Wrap algorithm.";
        internal static string Cryptography_KeyWrap_DecryptFailed => UsingResourceKeys() ? "Cryptography_KeyWrap_DecryptFailed" : "The ciphertext did not successfully decrypt with the instance key.";
        internal static string Cryptography_KeyWrap_InvalidLength => UsingResourceKeys() ? "Cryptography_KeyWrap_InvalidLength" : "The ciphertext is not a valid length for the Key Wrap with Padding Unwrap algorithm.";
        internal static string Cryptography_KeyWrap_Plaintext_InvalidLength => UsingResourceKeys() ? "Cryptography_KeyWrap_Plaintext_InvalidLength" : "The plaintext is not a valid length for the Key Wrap algorithm.";
        internal static string Cryptography_MatchBlockSize => UsingResourceKeys() ? "Cryptography_MatchBlockSize" : "The specified plaintext size is not valid for the padding and block size.";
        internal static string Cryptography_MatchFeedbackSize => UsingResourceKeys() ? "Cryptography_MatchFeedbackSize" : "The specified plaintext size is not valid for the padding and feedback size.";
        internal static string Cryptography_MissingIV => UsingResourceKeys() ? "Cryptography_MissingIV" : "The cipher mode specified requires that an initialization vector (IV) be used.";
        internal static string Cryptography_MustTransformWholeBlock => UsingResourceKeys() ? "Cryptography_MustTransformWholeBlock" : "TransformBlock may only process bytes in block sized increments.";
        internal static string Cryptography_NotRetrievable => UsingResourceKeys() ? "Cryptography_NotRetrievable" : "The key contents are not retrievable.";
        internal static string Cryptography_NotValidPrivateKey => UsingResourceKeys() ? "Cryptography_NotValidPrivateKey" : "Key is not a valid private key.";
        internal static string Cryptography_NotValidPublicOrPrivateKey => UsingResourceKeys() ? "Cryptography_NotValidPublicOrPrivateKey" : "Key is not a valid public or private key.";
        internal static string Cryptography_Oid_InvalidName => UsingResourceKeys() ? "Cryptography_Oid_InvalidName" : "No OID value matches this name.";
        internal static string Cryptography_Oid_InvalidValue => UsingResourceKeys() ? "Cryptography_Oid_InvalidValue" : "The OID value is invalid.";
        internal static string Cryptography_Oid_SetOnceFriendlyName => UsingResourceKeys() ? "Cryptography_Oid_SetOnceFriendlyName" : "The OID friendly name cannot be changed from its current value.";
        internal static string Cryptography_Oid_SetOnceValue => UsingResourceKeys() ? "Cryptography_Oid_SetOnceValue" : "The OID value cannot be changed from its current value.";
        internal static string Cryptography_OpenInvalidHandle => UsingResourceKeys() ? "Cryptography_OpenInvalidHandle" : "Cannot open an invalid handle.";
        internal static string Cryptography_OverlappingBuffers => UsingResourceKeys() ? "Cryptography_OverlappingBuffers" : "One or more provided buffers overlap.";
        internal static string Cryptography_OwnerNotCurrentUser => UsingResourceKeys() ? "Cryptography_OwnerNotCurrentUser" : "The owner of '{0}' is not the current user.";
        internal static string Cryptography_PartialBlock => UsingResourceKeys() ? "Cryptography_PartialBlock" : "The input data is not a complete block.";
        internal static string Cryptography_PasswordDerivedBytes_TooManyBytes => UsingResourceKeys() ? "Cryptography_PasswordDerivedBytes_TooManyBytes" : "Requested number of bytes exceeds the maximum.";
        internal static string Cryptography_PasswordDerivedBytes_ValuesFixed => UsingResourceKeys() ? "Cryptography_PasswordDerivedBytes_ValuesFixed" : "Value of '{0}' cannot be changed after the bytes have been retrieved.";
        internal static string Cryptography_Pfx_BadKeyReference => UsingResourceKeys() ? "Cryptography_Pfx_BadKeyReference" : "A certificate referenced a private key which was already referenced, or could not be loaded.";
        internal static string Cryptography_Pfx_BadPassword => UsingResourceKeys() ? "Cryptography_Pfx_BadPassword" : "The certificate data cannot be read with the provided password, the password may be incorrect.";
        internal static string Cryptography_Pfx_NoCertificates => UsingResourceKeys() ? "Cryptography_Pfx_NoCertificates" : "The provided PFX data contains no certificates.";
        internal static string Cryptography_Pkcs12_CannotProcessEncryptedSafeContents => UsingResourceKeys() ? "Cryptography_Pkcs12_CannotProcessEncryptedSafeContents" : "This operation is not valid on an encrypted or enveloped Pkcs12SafeContents.";
        internal static string Cryptography_Pkcs12_CertBagNotX509 => UsingResourceKeys() ? "Cryptography_Pkcs12_CertBagNotX509" : "The Pkcs12CertBag contents are not an X.509 certificate.";
        internal static string Cryptography_Pkcs12_PfxIsSealed => UsingResourceKeys() ? "Cryptography_Pkcs12_PfxIsSealed" : "The Pkcs12Builder can no longer be modified because one of the Seal methods was already invoked.";
        internal static string Cryptography_Pkcs12_PfxMustBeSealed => UsingResourceKeys() ? "Cryptography_Pkcs12_PfxMustBeSealed" : "One of the Seal methods must be invoked on the Pkcs12Builder before invoking an Encode method.";
        internal static string Cryptography_Pkcs12_SafeContentsIsEncrypted => UsingResourceKeys() ? "Cryptography_Pkcs12_SafeContentsIsEncrypted" : "Cannot enumerate the contents of an encrypted or enveloped Pkcs12SafeContents.";
        internal static string Cryptography_Pkcs12_SafeContentsIsReadOnly => UsingResourceKeys() ? "Cryptography_Pkcs12_SafeContentsIsReadOnly" : "New Pkcs12SafeBag values cannot be added to a Pkcs12SafeContents that was read from existing data.";
        internal static string Cryptography_Pkcs12_WrongModeForDecrypt => UsingResourceKeys() ? "Cryptography_Pkcs12_WrongModeForDecrypt" : "This decryption operation applies to 'Pkcs12ConfidentialityMode.{0}', but the target object is in 'Pkcs12ConfidentialityMode.{1}'.";
        internal static string Cryptography_Pkcs12_WrongModeForVerify => UsingResourceKeys() ? "Cryptography_Pkcs12_WrongModeForVerify" : "This verification operation applies to 'Pkcs12IntegrityMode.{0}', but the target object is in 'Pkcs12IntegrityMode.{1}'.";
        internal static string Cryptography_Pkcs8_EncryptedReadFailed => UsingResourceKeys() ? "Cryptography_Pkcs8_EncryptedReadFailed" : "The EncryptedPrivateKeyInfo structure was decoded but was not successfully interpreted, the password may be incorrect.";
        internal static string Cryptography_Pkcs9_AttributeMismatch => UsingResourceKeys() ? "Cryptography_Pkcs9_AttributeMismatch" : "The parameter should be a PKCS 9 attribute.";
        internal static string Cryptography_Pkcs9_MultipleSigningTimeNotAllowed => UsingResourceKeys() ? "Cryptography_Pkcs9_MultipleSigningTimeNotAllowed" : "Cannot add multiple PKCS 9 signing time attributes.";
        internal static string Cryptography_PlaintextCiphertextLengthMismatch => UsingResourceKeys() ? "Cryptography_PlaintextCiphertextLengthMismatch" : "Plaintext and ciphertext must have the same length.";
        internal static string Cryptography_PlaintextTooLarge => UsingResourceKeys() ? "Cryptography_PlaintextTooLarge" : "The specified plaintext size is too large.";
        internal static string Cryptography_PrivateKey_DoesNotMatch => UsingResourceKeys() ? "Cryptography_PrivateKey_DoesNotMatch" : "The provided key does not match the public key for this certificate.";
        internal static string Cryptography_PrivateKey_WrongAlgorithm => UsingResourceKeys() ? "Cryptography_PrivateKey_WrongAlgorithm" : "The provided key does not match the public key algorithm for this certificate.";
        internal static string Cryptography_RC2_EKS40 => UsingResourceKeys() ? "Cryptography_RC2_EKS40" : "EffectiveKeySize value must be at least 40 bits.";
        internal static string Cryptography_RC2_EKSKS => UsingResourceKeys() ? "Cryptography_RC2_EKSKS" : "KeySize value must be at least as large as the EffectiveKeySize value.";
        internal static string Cryptography_RC2_EKSKS2 => UsingResourceKeys() ? "Cryptography_RC2_EKSKS2" : "EffectiveKeySize must be the same as KeySize in this implementation.";
        internal static string Cryptography_RSAPrivateKey_VersionTooNew => UsingResourceKeys() ? "Cryptography_RSAPrivateKey_VersionTooNew" : "The provided RSAPrivateKey value has version '{0}', but version '{1}' is the maximum supported.";
        internal static string Cryptography_RSA_DecryptWrongSize => UsingResourceKeys() ? "Cryptography_RSA_DecryptWrongSize" : "The length of the data to decrypt is not valid for the size of this key.";
        internal static string Cryptography_Rijndael_BlockSize => UsingResourceKeys() ? "Cryptography_Rijndael_BlockSize" : "BlockSize must be 128 in this implementation.";
        internal static string Cryptography_TlsRequires64ByteSeed => UsingResourceKeys() ? "Cryptography_TlsRequires64ByteSeed" : "The TLS key derivation function requires a seed value of exactly 64 bytes.";
        internal static string Cryptography_Unix_X509_DisallowedStoreNotEmpty => UsingResourceKeys() ? "Cryptography_Unix_X509_DisallowedStoreNotEmpty" : "The Disallowed store is not supported on this platform, but already has data. All files under '{0}' must be removed.";
        internal static string Cryptography_Unix_X509_MachineStoresReadOnly => UsingResourceKeys() ? "Cryptography_Unix_X509_MachineStoresReadOnly" : "Unix LocalMachine X509Stores are read-only for all users.";
        internal static string Cryptography_Unix_X509_MachineStoresRootOnly => UsingResourceKeys() ? "Cryptography_Unix_X509_MachineStoresRootOnly" : "Unix LocalMachine X509Store is limited to the Root and CertificateAuthority stores.";
        internal static string Cryptography_Unix_X509_NoDisallowedStore => UsingResourceKeys() ? "Cryptography_Unix_X509_NoDisallowedStore" : "The Disallowed store is not supported on this platform.";
        internal static string Cryptography_Unix_X509_PropertyNotSettable => UsingResourceKeys() ? "Cryptography_Unix_X509_PropertyNotSettable" : "The {0} value cannot be set on Unix.";
        internal static string Cryptography_Unix_X509_SerializedExport => UsingResourceKeys() ? "Cryptography_Unix_X509_SerializedExport" : "X509ContentType.SerializedCert and X509ContentType.SerializedStore are not supported on Unix.";
        internal static string Cryptography_UnknownAlgorithmIdentifier => UsingResourceKeys() ? "Cryptography_UnknownAlgorithmIdentifier" : "The algorithm identified by '{0}' is unknown, not valid for the requested usage, or was not handled.";
        internal static string Cryptography_UnknownHashAlgorithm => UsingResourceKeys() ? "Cryptography_UnknownHashAlgorithm" : "'{0}' is not a known hash algorithm.";
        internal static string Cryptography_UnknownKeyAlgorithm => UsingResourceKeys() ? "Cryptography_UnknownKeyAlgorithm" : "'{0}' is not a known key algorithm.";
        internal static string Cryptography_UnknownPaddingMode => UsingResourceKeys() ? "Cryptography_UnknownPaddingMode" : "Unknown padding mode used.";
        internal static string Cryptography_UnknownSignatureFormat => UsingResourceKeys() ? "Cryptography_UnknownSignatureFormat" : "The signature format '{0}' is unknown.";
        internal static string Cryptography_UnmappedOpenSslCode => UsingResourceKeys() ? "Cryptography_UnmappedOpenSslCode" : "OpenSSL mapping function {0} reported unhandled error code '{1}'.";
        internal static string Cryptography_X500_MultiValued => UsingResourceKeys() ? "Cryptography_X500_MultiValued" : "Single-element methods are not valid on an X.500 Relative Distinguished Name that has multiple elements.";
        internal static string Cryptography_X509_ChainBuildingFailed => UsingResourceKeys() ? "Cryptography_X509_ChainBuildingFailed" : "An unknown chain building error occurred.";
        internal static string Cryptography_X509_ExportFailed => UsingResourceKeys() ? "Cryptography_X509_ExportFailed" : "The certificate export operation failed.";
        internal static string Cryptography_X509_ExtensionMismatch => UsingResourceKeys() ? "Cryptography_X509_ExtensionMismatch" : "The parameter should be an X509Extension.";
        internal static string Cryptography_X509_NoOrMismatchedPemKey => UsingResourceKeys() ? "Cryptography_X509_NoOrMismatchedPemKey" : "The key contents do not contain a PEM, the content is malformed, or the key does not match the certificate.";
        internal static string Cryptography_X509_NoPemCertificate => UsingResourceKeys() ? "Cryptography_X509_NoPemCertificate" : "The certificate contents do not contain a PEM with a CERTIFICATE label, or the content is malformed.";
        internal static string Cryptography_X509_InvalidContentType => UsingResourceKeys() ? "Cryptography_X509_InvalidContentType" : "Invalid content type.";
        internal static string Cryptography_X509_InvalidFindType => UsingResourceKeys() ? "Cryptography_X509_InvalidFindType" : "Invalid find type.";
        internal static string Cryptography_X509_InvalidFindValue => UsingResourceKeys() ? "Cryptography_X509_InvalidFindValue" : "Invalid find value.";
        internal static string Cryptography_X509_InvalidFlagCombination => UsingResourceKeys() ? "Cryptography_X509_InvalidFlagCombination" : "The flags '{0}' may not be specified together.";
        internal static string Cryptography_X509_PKCS12_LimitExceeded => UsingResourceKeys() ? "Cryptography_X509_PKCS12_LimitExceeded" : "The PKCS#12/PFX violated the '{0}' limit.";
        internal static string Cryptography_X509_PKCS12_LimitsReadOnly => UsingResourceKeys() ? "Cryptography_X509_PKCS12_LimitsReadOnly" : "This Pkcs12LoaderLimits object has been made read-only and can no longer be modified.";
        internal static string Cryptography_X509_PKCS7_NoSigner => UsingResourceKeys() ? "Cryptography_X509_PKCS7_NoSigner" : "Cannot find the original signer.";
        internal static string Cryptography_X509_PfxWithoutPassword_MaxAllowedIterationsExceeded => UsingResourceKeys() ? "Cryptography_X509_PfxWithoutPassword_MaxAllowedIterationsExceeded" : "PKCS12 (PFX) without a supplied password has exceeded maximum allowed iterations. See https://go.microsoft.com/fwlink/?linkid=2233907 for more information.";
        internal static string Cryptography_X509_StoreAddFailure => UsingResourceKeys() ? "Cryptography_X509_StoreAddFailure" : "The X509 certificate could not be added to the store.";
        internal static string Cryptography_X509_StoreNoFileAvailable => UsingResourceKeys() ? "Cryptography_X509_StoreNoFileAvailable" : "The X509 certificate could not be added to the store because all candidate file names were in use.";
        internal static string Cryptography_X509_StoreNotFound => UsingResourceKeys() ? "Cryptography_X509_StoreNotFound" : "The specified X509 certificate store does not exist.";
        internal static string Cryptography_X509_StoreNotOpen => UsingResourceKeys() ? "Cryptography_X509_StoreNotOpen" : "The X509 certificate store has not been opened.";
        internal static string Cryptography_X509_StoreReadOnly => UsingResourceKeys() ? "Cryptography_X509_StoreReadOnly" : "The X509 certificate store is read-only.";
        internal static string Cryptography_XmlKeyParsingNotSupported => UsingResourceKeys() ? "Cryptography_XmlKeyParsingNotSupported" : "Reading a key from XML is not supported on NetWasm. Import the key with ImportParameters, or from DER or PEM.";
        internal static string HashNameMultipleSetNotSupported => UsingResourceKeys() ? "HashNameMultipleSetNotSupported" : "Setting the hashname after it's already been set is not supported on this platform.";
        internal static string InvalidOperation_DuplicateItemNotAllowed => UsingResourceKeys() ? "InvalidOperation_DuplicateItemNotAllowed" : "Duplicate items are not allowed in the collection.";
        internal static string InvalidOperation_EnumNotStarted => UsingResourceKeys() ? "InvalidOperation_EnumNotStarted" : "Enumeration has not started. Call MoveNext.";
        internal static string InvalidOperation_IncorrectImplementation => UsingResourceKeys() ? "InvalidOperation_IncorrectImplementation" : "The algorithm's implementation is incorrect.";
        internal static string InvalidOperation_UnsupportedBlockSize => UsingResourceKeys() ? "InvalidOperation_UnsupportedBlockSize" : "The algorithm's block size is not supported.";
        internal static string InvalidOperation_WrongOidInAsnCollection => UsingResourceKeys() ? "InvalidOperation_WrongOidInAsnCollection" : "AsnEncodedData element in the collection has wrong Oid value: expected = '{0}', actual = '{1}'.";
        internal static string NotSupported_ImmutableX509Certificate => UsingResourceKeys() ? "NotSupported_ImmutableX509Certificate" : "X509Certificate is immutable on this platform. Use the equivalent constructor instead.";
        internal static string NotSupported_KeyAlgorithm => UsingResourceKeys() ? "NotSupported_KeyAlgorithm" : "The certificate key algorithm is not supported.";
        internal static string NotSupported_LegacyBasicConstraints => UsingResourceKeys() ? "NotSupported_LegacyBasicConstraints" : "The X509 Basic Constraints extension with OID 2.5.29.10 is not supported.";
        internal static string NotSupported_Method => UsingResourceKeys() ? "NotSupported_Method" : "Method not supported.";
        internal static string NotSupported_SubclassOverride => UsingResourceKeys() ? "NotSupported_SubclassOverride" : "Method not supported. Derived class must override.";
        internal static string NotSupported_UnreadableStream => UsingResourceKeys() ? "NotSupported_UnreadableStream" : "Stream does not support reading.";
        internal static string NotSupported_UnseekableStream => UsingResourceKeys() ? "NotSupported_UnseekableStream" : "Stream does not support seeking.";
        internal static string NotSupported_UnwritableStream => UsingResourceKeys() ? "NotSupported_UnwritableStream" : "Stream does not support writing.";
        internal static string PersistedFiles_NoHomeDirectory => UsingResourceKeys() ? "PersistedFiles_NoHomeDirectory" : "The home directory of the current user could not be determined.";
        internal static string PlatformNotSupported_CryptographyOpenSSL => UsingResourceKeys() ? "PlatformNotSupported_CryptographyOpenSSL" : "OpenSSL is not supported on this platform.";
        internal static string PlatformNotSupported_CryptographyOpenSSLNotFound => UsingResourceKeys() ? "PlatformNotSupported_CryptographyOpenSSLNotFound" : "OpenSSL is required for algorithm '{0}' but could not be found or loaded.";
        internal static string PlatformNotSupported_CryptographyOpenSSLProvidersNotSupported => UsingResourceKeys() ? "PlatformNotSupported_CryptographyOpenSSLProvidersNotSupported" : "OpenSSL providers are not supported on this platform.";
        internal static string Security_InvalidValue => UsingResourceKeys() ? "Security_InvalidValue" : "The {0} value was invalid.";
        internal static string SystemSecurityCryptography_PlatformNotSupported => UsingResourceKeys() ? "SystemSecurityCryptography_PlatformNotSupported" : "System.Security.Cryptography is not supported on this platform.";
    }
}
