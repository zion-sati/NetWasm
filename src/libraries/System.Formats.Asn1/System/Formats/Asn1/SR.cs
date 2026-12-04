// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Formats.Asn1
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

        internal static string ArgumentOutOfRange_NeedNonNegNum => UsingResourceKeys() ? "ArgumentOutOfRange_NeedNonNegNum" :
            "Non-negative number required.";
        internal static string Argument_DestinationTooShort => UsingResourceKeys() ? "Argument_DestinationTooShort" :
            "Destination is too short.";
        internal static string Argument_EnumeratedValueBackingTypeNotSupported => UsingResourceKeys() ? "Argument_EnumeratedValueBackingTypeNotSupported" :
            "Enumerations with a backing type of '{0}' are not supported for ReadEnumeratedValue.";
        internal static string Argument_EnumeratedValueRequiresNonFlagsEnum => UsingResourceKeys() ? "Argument_EnumeratedValueRequiresNonFlagsEnum" :
            "ASN.1 Enumerated values only apply to enum types without the [Flags] attribute.";
        internal static string Argument_IntegerCannotBeEmpty => UsingResourceKeys() ? "Argument_IntegerCannotBeEmpty" :
            "An integer value cannot be empty.";
        internal static string Argument_IntegerRedundantByte => UsingResourceKeys() ? "Argument_IntegerRedundantByte" :
            "The first 9 bits of the integer value all have the same value. Ensure the input is in big-endian byte order and that all redundant leading bytes have been removed.";
        internal static string Argument_InvalidOidValue => UsingResourceKeys() ? "Argument_InvalidOidValue" :
            "The OID value is invalid.";
        internal static string Argument_NamedBitListRequiresFlagsEnum => UsingResourceKeys() ? "Argument_NamedBitListRequiresFlagsEnum" :
            "Named bit list operations require an enum with the [Flags] attribute.";
        internal static string Argument_SourceOverlapsDestination => UsingResourceKeys() ? "Argument_SourceOverlapsDestination" :
            "The destination buffer overlaps the source buffer.";
        internal static string Argument_Tag_NotCharacterString => UsingResourceKeys() ? "Argument_Tag_NotCharacterString" :
            "The specified tag has the Universal TagClass, but the TagValue does not correspond with a known character string type.";
        internal static string Argument_UniversalValueIsFixed => UsingResourceKeys() ? "Argument_UniversalValueIsFixed" :
            "Tags with TagClass Universal must have the appropriate TagValue value for the data type being read or written.";
        internal static string Argument_UnusedBitCountMustBeZero => UsingResourceKeys() ? "Argument_UnusedBitCountMustBeZero" :
            "Unused bit count must be 0 when the bit string is empty.";
        internal static string Argument_UnusedBitCountRange => UsingResourceKeys() ? "Argument_UnusedBitCountRange" :
            "Unused bit count must be between 0 and 7, inclusive.";
        internal static string Argument_UnusedBitWasSet => UsingResourceKeys() ? "Argument_UnusedBitWasSet" :
            "One or more of the bits covered by the provided unusedBitCount value is set. All unused bits must be cleared.";
        internal static string Argument_WriteEncodedValue_OneValueAtATime => UsingResourceKeys() ? "Argument_WriteEncodedValue_OneValueAtATime" :
            "The input to WriteEncodedValue must represent a single encoded value with no trailing data.";
        internal static string AsnWriter_EncodeUnbalancedStack => UsingResourceKeys() ? "AsnWriter_EncodeUnbalancedStack" :
            "Encode cannot be called while a Sequence, Set-Of, or Octet String is still open.";
        internal static string AsnWriter_ModifyingWhileEncoding => UsingResourceKeys() ? "AsnWriter_ModifyingWhileEncoding" :
            "The AsnWriter cannot be written to while performing the Encode callback.";
        internal static string AsnWriter_PopWrongTag => UsingResourceKeys() ? "AsnWriter_PopWrongTag" :
            "Cannot pop the requested tag as it is not currently in progress.";
        internal static string ContentException_CerRequiresIndefiniteLength => UsingResourceKeys() ? "ContentException_CerRequiresIndefiniteLength" :
            "A constructed tag used a definite length encoding, which is invalid for CER data. The input may be encoded with BER or DER.";
        internal static string ContentException_ConstructedEncodingRequired => UsingResourceKeys() ? "ContentException_ConstructedEncodingRequired" :
            "The encoded value uses a primitive encoding, which is invalid for '{0}' values.";
        internal static string ContentException_DefaultMessage => UsingResourceKeys() ? "ContentException_DefaultMessage" :
            "The ASN.1 value is invalid.";
        internal static string ContentException_EnumeratedValueTooBig => UsingResourceKeys() ? "ContentException_EnumeratedValueTooBig" :
            "The encoded enumerated value is larger than the value size of the '{0}' enum.";
        internal static string ContentException_InvalidTag => UsingResourceKeys() ? "ContentException_InvalidTag" :
            "The provided data does not represent a valid tag.";
        internal static string ContentException_InvalidUnderCerOrDer_TryBer => UsingResourceKeys() ? "ContentException_InvalidUnderCerOrDer_TryBer" :
            "The encoded value is not valid under the selected encoding, but it may be valid under the BER encoding.";
        internal static string ContentException_InvalidUnderCer_TryBerOrDer => UsingResourceKeys() ? "ContentException_InvalidUnderCer_TryBerOrDer" :
            "The encoded value is not valid under the selected encoding, but it may be valid under the BER or DER encoding.";
        internal static string ContentException_InvalidUnderDer_TryBerOrCer => UsingResourceKeys() ? "ContentException_InvalidUnderDer_TryBerOrCer" :
            "The encoded value is not valid under the selected encoding, but it may be valid under the BER or CER encoding.";
        internal static string ContentException_LengthExceedsPayload => UsingResourceKeys() ? "ContentException_LengthExceedsPayload" :
            "The encoded length exceeds the number of bytes remaining in the input buffer.";
        internal static string ContentException_LengthRuleSetConstraint => UsingResourceKeys() ? "ContentException_LengthRuleSetConstraint" :
            "The encoded length is not valid under the requested encoding rules, the value may be valid under the BER encoding.";
        internal static string ContentException_LengthTooBig => UsingResourceKeys() ? "ContentException_LengthTooBig" :
            "The encoded length exceeds the maximum supported by this library (Int32.MaxValue).";
        internal static string ContentException_NamedBitListValueTooBig => UsingResourceKeys() ? "ContentException_NamedBitListValueTooBig" :
            "The encoded named bit list value is larger than the value size of the '{0}' enum.";
        internal static string ContentException_OidTooBig => UsingResourceKeys() ? "ContentException_OidTooBig" :
            "The encoded object identifier (OID) exceeds the limits supported by this library. Supported OIDs are limited to 64 arcs and each subidentifier is limited to a 128-bit value.";
        internal static string ContentException_PrimitiveEncodingRequired => UsingResourceKeys() ? "ContentException_PrimitiveEncodingRequired" :
            "The encoded value uses a constructed encoding, which is invalid for '{0}' values.";
        internal static string ContentException_SetOfNotSorted => UsingResourceKeys() ? "ContentException_SetOfNotSorted" :
            "The encoded set is not sorted as required by the current encoding rules. The value may be valid under the BER encoding, or you can ignore the sort validation by specifying skipSortValidation=true.";
        internal static string ContentException_TooMuchData => UsingResourceKeys() ? "ContentException_TooMuchData" :
            "The last expected value has been read, but the reader still has pending data. This value may be from a newer schema, or is corrupt.";
        internal static string ContentException_WrongTag => UsingResourceKeys() ? "ContentException_WrongTag" :
            "The provided data is tagged with '{0}' class value '{1}', but it should have been '{2}' class value '{3}'.";
        internal static string Cryptography_Der_Invalid_Encoding => UsingResourceKeys() ? "Cryptography_Der_Invalid_Encoding" :
            "ASN1 corrupted data.";
    }
}
