// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings these sources use, from System.Private.DataContractSerialization's Strings.resx at dotnet/runtime
// 811225a4, plus the NetWasm_ messages of NetWasm's adaptations.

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

        internal static string CombinedPrefixNSLength => UsingResourceKeys() ? "CombinedPrefixNSLength" : "The combined length of the prefix and namespace must not be greater than {0}.";
        internal static string ErrorDeserializing => UsingResourceKeys() ? "ErrorDeserializing" : "There was an error deserializing the object {0}. {1}";
        internal static string ErrorSerializing => UsingResourceKeys() ? "ErrorSerializing" : "There was an error serializing the object {0}. {1}";
        internal static string ErrorTypeInfo => UsingResourceKeys() ? "ErrorTypeInfo" : "of type {0}";
        internal static string GenericCallbackException => UsingResourceKeys() ? "GenericCallbackException" : "A user callback threw an exception.  Check the exception stack and inner exception to determine the callback that failed.";
        internal static string InvalidCharacterEncountered => UsingResourceKeys() ? "InvalidCharacterEncountered" : "Encountered invalid character '{0}'.";
        internal static string InvalidInclusivePrefixListCollection => UsingResourceKeys() ? "InvalidInclusivePrefixListCollection" : "The inclusive namespace prefix collection cannot contain null as one of the items.";
        internal static string InvalidLocalNameEmpty => UsingResourceKeys() ? "InvalidLocalNameEmpty" : "The empty string is not a valid local name.";
        internal static string JsonAttributeAlreadyWritten => UsingResourceKeys() ? "JsonAttributeAlreadyWritten" : "Cannot write attribute with local name '{0}' multiple times.";
        internal static string JsonAttributeMustHaveElement => UsingResourceKeys() ? "JsonAttributeMustHaveElement" : "WriteStartElement must be called at least once before WriteStartAttribute may be called.";
        internal static string JsonCannotWriteStandaloneTextAfterQuotedText => UsingResourceKeys() ? "JsonCannotWriteStandaloneTextAfterQuotedText" : "Cannot write a CLR value that maps to number, array, object, true, false or null in JSON after a string value has been written.";
        internal static string JsonCannotWriteTextAfterNonTextAttribute => UsingResourceKeys() ? "JsonCannotWriteTextAfterNonTextAttribute" : "Attempted to write text after writing attribute type='{0}'. Text may be written only after the attributes type='number', type='boolean', or type='string'.";
        internal static string JsonEncodingNotSupported => UsingResourceKeys() ? "JsonEncodingNotSupported" : "Encoding not supported in JSON. UTF-8, Unicode, and BigEndianUnicode are the only supported encodings.";
        internal static string JsonEncounteredUnexpectedCharacter => UsingResourceKeys() ? "JsonEncounteredUnexpectedCharacter" : "Encountered unexpected character '{0}'.";
        internal static string JsonEndElementNoOpenNodes => UsingResourceKeys() ? "JsonEndElementNoOpenNodes" : "No corresponding start element is open.";
        internal static string JsonExpectedEncoding => UsingResourceKeys() ? "JsonExpectedEncoding" : "The expected encoding '{0}' does not match the actual encoding '{1}'.";
        internal static string JsonInvalidBytes => UsingResourceKeys() ? "JsonInvalidBytes" : "Invalid byte encoding.";
        internal static string JsonInvalidDataTypeSpecifiedForServerType => UsingResourceKeys() ? "JsonInvalidDataTypeSpecifiedForServerType" : "Attempted to write an attribute '{0}'='{1}' after writing the attribute with local name '{2}'. The attribute with local name '{2}' is only valid with an attribute '{0}'='{3}'.";
        internal static string JsonInvalidFFFE => UsingResourceKeys() ? "JsonInvalidFFFE" : "Characters with hexadecimal values 0xFFFE and 0xFFFF are not valid.";
        internal static string JsonInvalidItemNameForArrayElement => UsingResourceKeys() ? "JsonInvalidItemNameForArrayElement" : "Encountered unexpected element local name '{0}' for item in collection. '{1}' is the only valid local name for elements in a collection.";
        internal static string JsonInvalidLocalNameEmpty => UsingResourceKeys() ? "JsonInvalidLocalNameEmpty" : "The empty string is not a valid local name in JSON.";
        internal static string JsonInvalidMethodBetweenStartEndAttribute => UsingResourceKeys() ? "JsonInvalidMethodBetweenStartEndAttribute" : "Cannot write content while an attribute is being written.";
        internal static string JsonInvalidRootElementName => UsingResourceKeys() ? "JsonInvalidRootElementName" : "Encountered invalid root element name '{0}'. '{1}' is the only allowed root element name.";
        internal static string JsonInvalidStartElementCall => UsingResourceKeys() ? "JsonInvalidStartElementCall" : "WriteStartElement can be called at only the start of a document or immediately after calling WriteEndElement.";
        internal static string JsonInvalidWriteState => UsingResourceKeys() ? "JsonInvalidWriteState" : "'{0}' cannot be called while WriteState is '{1}'.";
        internal static string JsonMethodNotSupported => UsingResourceKeys() ? "JsonMethodNotSupported" : "This XmlDictionaryWriter implementation does not support the '{0}' method.";
        internal static string JsonMultipleRootElementsNotAllowedOnWriter => UsingResourceKeys() ? "JsonMultipleRootElementsNotAllowedOnWriter" : "This XmlDictionaryWriter implementation does not support the writing of multiple root elements.";
        internal static string JsonMustSpecifyDataType => UsingResourceKeys() ? "JsonMustSpecifyDataType" : "You must write an attribute '{0}'='{1}' after writing the attribute with local name '{2}'.";
        internal static string JsonMustUseWriteStringForWritingAttributeValues => UsingResourceKeys() ? "JsonMustUseWriteStringForWritingAttributeValues" : "To write attribute values with this XmlDictionaryWriter implementation, you must write either string or char[] values.";
        internal static string JsonNamespaceMustBeEmpty => UsingResourceKeys() ? "JsonNamespaceMustBeEmpty" : "Encountered unexpected namespace '{0}'. The namespace must be empty.";
        internal static string JsonNestedArraysNotSupported => UsingResourceKeys() ? "JsonNestedArraysNotSupported" : "Nested arrays are not supported.";
        internal static string JsonNoMatchingStartAttribute => UsingResourceKeys() ? "JsonNoMatchingStartAttribute" : "There is no open attribute.";
        internal static string JsonNodeTypeArrayOrObjectNotSpecified => UsingResourceKeys() ? "JsonNodeTypeArrayOrObjectNotSpecified" : "WriteStartElement cannot be called immediately after WriteStartElement without writing the 'type'='array' or 'type='object' attribute.";
        internal static string JsonOffsetExceedsBufferSize => UsingResourceKeys() ? "JsonOffsetExceedsBufferSize" : "The specified offset exceeds the buffer size ({0} bytes).";
        internal static string JsonOnlyWhitespace => UsingResourceKeys() ? "JsonOnlyWhitespace" : "Unexpected character '{0}'. '{1}' can write only whitespace characters.";
        internal static string JsonOpenAttributeMustBeClosedFirst => UsingResourceKeys() ? "JsonOpenAttributeMustBeClosedFirst" : "Cannot call {0} while an attribute is being written.";
        internal static string JsonPrefixMustBeNullOrEmpty => UsingResourceKeys() ? "JsonPrefixMustBeNullOrEmpty" : "Encountered unexpected prefix '{0}'. The prefix must be null or empty.";
        internal static string JsonServerTypeSpecifiedForInvalidDataType => UsingResourceKeys() ? "JsonServerTypeSpecifiedForInvalidDataType" : "Attempted to write an attribute with local name '{0}' after writing the attribute '{1}'='{2}'. An attribute with local name '{0}' may be written only after writing the attribute '{1}'='{3}'.";
        internal static string JsonSizeExceedsRemainingBufferSpace => UsingResourceKeys() ? "JsonSizeExceedsRemainingBufferSpace" : "The specified size exceeds the remaining buffer space ('{0}' bytes).";
        internal static string JsonUnexpectedAttributeLocalName => UsingResourceKeys() ? "JsonUnexpectedAttributeLocalName" : "Encountered unexpected attribute local name '{0}'. 'type' and '__type' are the only allowed local names for attributes. 'type' can be used to influence how data is written; its valid values are 'object', 'string', 'number', 'null', 'boolean', and 'array'. '__type' can be used to provide type hint information to the writer.";
        internal static string JsonUnexpectedAttributeValue => UsingResourceKeys() ? "JsonUnexpectedAttributeValue" : "The attribute 'type' must have one of the following strings as its values: 'string', 'number', 'array', 'object', 'null', or 'boolean'.  Encountered unexpected value '{0}'";
        internal static string JsonUnexpectedEndOfFile => UsingResourceKeys() ? "JsonUnexpectedEndOfFile" : "Unexpected end of file.";
        internal static string JsonWriteArrayNotSupported => UsingResourceKeys() ? "JsonWriteArrayNotSupported" : "To write JSON arrays, use XML writer methods to write the attribute type='array' followed by methods like WriteStartElement (with the local name 'item'), WriteAttributeString, and WriteEndElement to write the JSON array items.";
        internal static string JsonWriterClosed => UsingResourceKeys() ? "JsonWriterClosed" : "The writer is closed.";
        internal static string JsonXmlInvalidDeclaration => UsingResourceKeys() ? "JsonXmlInvalidDeclaration" : "XML declaration can only be written at the beginning of the document.";
        internal static string JsonXmlProcessingInstructionNotSupported => UsingResourceKeys() ? "JsonXmlProcessingInstructionNotSupported" : "Processing instructions (other than the XML declaration) are not supported.";
        internal static string OffsetExceedsBufferSize => UsingResourceKeys() ? "OffsetExceedsBufferSize" : "The specified offset exceeds the buffer size ({0} bytes).";
        internal static string PlatformNotSupported_MtomEncoding => UsingResourceKeys() ? "PlatformNotSupported_MtomEncoding" : "The Message Transmission Optimization Mechanism (MTOM) message encoding is not supported on this platform.";
        internal static string QuotaCopyReadOnly => UsingResourceKeys() ? "QuotaCopyReadOnly" : "Cannot copy XmlDictionaryReaderQuotas. Target is readonly.";
        internal static string QuotaIsReadOnly => UsingResourceKeys() ? "QuotaIsReadOnly" : "The '{0}' quota is readonly.";
        internal static string SizeExceedsRemainingBufferSpace => UsingResourceKeys() ? "SizeExceedsRemainingBufferSpace" : "The specified size exceeds the remaining buffer space ({0} bytes).";
        internal static string UnexpectedEndOfFile => UsingResourceKeys() ? "UnexpectedEndOfFile" : "Unexpected end of file.";
        internal static string ValueMustBeInRange => UsingResourceKeys() ? "ValueMustBeInRange" : "The value of this argument must fall within the range {0} to {1}.";
        internal static string XmlArrayTooSmall => UsingResourceKeys() ? "XmlArrayTooSmall" : "Array too small.";
        internal static string XmlArrayTooSmallInput => UsingResourceKeys() ? "XmlArrayTooSmallInput" : "Array too small.  Length of available data must be at least {0}.";
        internal static string XmlArrayTooSmallOutput => UsingResourceKeys() ? "XmlArrayTooSmallOutput" : "Array too small.  Must be able to hold at least {0}.";
        internal static string XmlAsyncIsRunningException => UsingResourceKeys() ? "XmlAsyncIsRunningException" : "An asynchronous operation is already in progress.";
        internal static string XmlBadBOM => UsingResourceKeys() ? "XmlBadBOM" : "Unrecognized Byte Order Mark.";
        internal static string XmlBase64DataExpected => UsingResourceKeys() ? "XmlBase64DataExpected" : "Base64 encoded data expected. Found {0}.";
        internal static string XmlCDATAInvalidAtTopLevel => UsingResourceKeys() ? "XmlCDATAInvalidAtTopLevel" : "CData elements not valid at top level of an XML document.";
        internal static string XmlCanonicalizationNotStarted => UsingResourceKeys() ? "XmlCanonicalizationNotStarted" : "Canonicalization not started.";
        internal static string XmlCanonicalizationStarted => UsingResourceKeys() ? "XmlCanonicalizationStarted" : "Canonicalization already started.";
        internal static string XmlCloseCData => UsingResourceKeys() ? "XmlCloseCData" : "']]>' not valid in text node content.";
        internal static string XmlConversionOverflow => UsingResourceKeys() ? "XmlConversionOverflow" : "The value '{0}' cannot be represented with the type '{1}'.";
        internal static string XmlDeclMissing => UsingResourceKeys() ? "XmlDeclMissing" : "An XML declaration is required for all non UTF-8 documents.";
        internal static string XmlDeclMissingVersion => UsingResourceKeys() ? "XmlDeclMissingVersion" : "Version not found in XML declaration.";
        internal static string XmlDeclNotFirst => UsingResourceKeys() ? "XmlDeclNotFirst" : "No characters can appear before the XML declaration.";
        internal static string XmlDeclarationRequired => UsingResourceKeys() ? "XmlDeclarationRequired" : "An XML declaration with an encoding is required for all non UTF-8 documents.";
        internal static string XmlDictionaryStringIDRange => UsingResourceKeys() ? "XmlDictionaryStringIDRange" : "XmlDictionaryString IDs must be in the range from {0} to {1}.";
        internal static string XmlDictionaryStringIDUndefinedSession => UsingResourceKeys() ? "XmlDictionaryStringIDUndefinedSession" : "XmlDictionaryString ID {0} not defined in the XmlBinaryReaderSession.";
        internal static string XmlDictionaryStringIDUndefinedStatic => UsingResourceKeys() ? "XmlDictionaryStringIDUndefinedStatic" : "XmlDictionaryString ID {0} not defined in the static dictionary.";
        internal static string XmlDuplicateAttribute => UsingResourceKeys() ? "XmlDuplicateAttribute" : "Duplicate attribute found. Both '{0}' and '{1}' are from the namespace '{2}'.";
        internal static string XmlElementAttributes => UsingResourceKeys() ? "XmlElementAttributes" : "Only Element nodes have attributes.";
        internal static string XmlEmptyNamespaceRequiresNullPrefix => UsingResourceKeys() ? "XmlEmptyNamespaceRequiresNullPrefix" : "The empty namespace requires a null or empty prefix.";
        internal static string XmlEncodingMismatch => UsingResourceKeys() ? "XmlEncodingMismatch" : "The encoding in the declaration '{0}' does not match the encoding of the document '{1}'.";
        internal static string XmlEncodingNotSupported => UsingResourceKeys() ? "XmlEncodingNotSupported" : "XML encoding not supported.";
        internal static string XmlEndElementExpected => UsingResourceKeys() ? "XmlEndElementExpected" : "End element '{0}' from namespace '{1}' expected. Found {2}.";
        internal static string XmlEndElementNoOpenNodes => UsingResourceKeys() ? "XmlEndElementNoOpenNodes" : "No corresponding start element is open.";
        internal static string XmlExpectedEncoding => UsingResourceKeys() ? "XmlExpectedEncoding" : "The expected encoding '{0}' does not match the actual encoding '{1}'.";
        internal static string XmlFoundCData => UsingResourceKeys() ? "XmlFoundCData" : "cdata '{0}'";
        internal static string XmlFoundComment => UsingResourceKeys() ? "XmlFoundComment" : "comment '{0}'";
        internal static string XmlFoundElement => UsingResourceKeys() ? "XmlFoundElement" : "element '{0}' from namespace '{1}'";
        internal static string XmlFoundEndElement => UsingResourceKeys() ? "XmlFoundEndElement" : "end element '{0}' from namespace '{1}'";
        internal static string XmlFoundEndOfFile => UsingResourceKeys() ? "XmlFoundEndOfFile" : "end of file";
        internal static string XmlFoundNodeType => UsingResourceKeys() ? "XmlFoundNodeType" : "node {0}";
        internal static string XmlFoundText => UsingResourceKeys() ? "XmlFoundText" : "text '{0}'";
        internal static string XmlFullStartElementExpected => UsingResourceKeys() ? "XmlFullStartElementExpected" : "Non-empty start element expected. Found {0}.";
        internal static string XmlFullStartElementLocalNameNsExpected => UsingResourceKeys() ? "XmlFullStartElementLocalNameNsExpected" : "Non-empty start element '{0}' from namespace '{1}' expected. Found {2}.";
        internal static string XmlFullStartElementNameExpected => UsingResourceKeys() ? "XmlFullStartElementNameExpected" : "Non-empty start element '{0}' expected. Found {1}.";
        internal static string XmlIDDefined => UsingResourceKeys() ? "XmlIDDefined" : "ID already defined.";
        internal static string XmlIllegalOutsideRoot => UsingResourceKeys() ? "XmlIllegalOutsideRoot" : "Text cannot be written outside the root element.";
        internal static string XmlInvalidBase64Length => UsingResourceKeys() ? "XmlInvalidBase64Length" : "Base64 sequence length ({0}) not valid. Must be a multiple of 4.";
        internal static string XmlInvalidBase64Sequence => UsingResourceKeys() ? "XmlInvalidBase64Sequence" : "The characters '{0}' at offset {1} are not a valid Base64 sequence.";
        internal static string XmlInvalidBinHexLength => UsingResourceKeys() ? "XmlInvalidBinHexLength" : "BinHex sequence length ({0}) not valid. Must be a multiple of 2.";
        internal static string XmlInvalidBinHexSequence => UsingResourceKeys() ? "XmlInvalidBinHexSequence" : "The characters '{0}' at offset {1} are not a valid BinHex sequence.";
        internal static string XmlInvalidBytes => UsingResourceKeys() ? "XmlInvalidBytes" : "Invalid byte encoding.";
        internal static string XmlInvalidCharRef => UsingResourceKeys() ? "XmlInvalidCharRef" : "Character reference not valid.";
        internal static string XmlInvalidCommentChars => UsingResourceKeys() ? "XmlInvalidCommentChars" : "XML comments cannot contain '--' or end with '-'.";
        internal static string XmlInvalidConversion => UsingResourceKeys() ? "XmlInvalidConversion" : "The value '{0}' cannot be parsed as the type '{1}'.";
        internal static string XmlInvalidConversionWithoutValue => UsingResourceKeys() ? "XmlInvalidConversionWithoutValue" : "The value cannot be parsed as the type '{0}'.";
        internal static string XmlInvalidDeclaration => UsingResourceKeys() ? "XmlInvalidDeclaration" : "XML declaration can only be written at the beginning of the document.";
        internal static string XmlInvalidDepth => UsingResourceKeys() ? "XmlInvalidDepth" : "Cannot call '{0}' while Depth is '{1}'.";
        internal static string XmlInvalidEncoding_UTF8 => UsingResourceKeys() ? "XmlInvalidEncoding_UTF8" : "XML encoding must be 'UTF-8'.";
        internal static string XmlInvalidFFFE => UsingResourceKeys() ? "XmlInvalidFFFE" : "Characters with hexadecimal values 0xFFFE and 0xFFFF are not valid.";
        internal static string XmlInvalidFormat => UsingResourceKeys() ? "XmlInvalidFormat" : "The input source is not correctly formatted.";
        internal static string XmlInvalidHighSurrogate => UsingResourceKeys() ? "XmlInvalidHighSurrogate" : "High surrogate char '0x{0}' not valid. High surrogate chars range from 0xD800 to 0xDBFF.";
        internal static string XmlInvalidID => UsingResourceKeys() ? "XmlInvalidID" : "ID must be >";
        internal static string XmlInvalidLowSurrogate => UsingResourceKeys() ? "XmlInvalidLowSurrogate" : "Low surrogate char '0x{0}' not valid. Low surrogate chars range from 0xDC00 to 0xDFFF.";
        internal static string XmlInvalidOperation => UsingResourceKeys() ? "XmlInvalidOperation" : "The reader cannot be advanced.";
        internal static string XmlInvalidPrefixState => UsingResourceKeys() ? "XmlInvalidPrefixState" : "A prefix cannot be defined while WriteState is '{0}'.";
        internal static string XmlInvalidQualifiedName => UsingResourceKeys() ? "XmlInvalidQualifiedName" : "Expected XML qualified name. Found '{0}'.";
        internal static string XmlInvalidRootData => UsingResourceKeys() ? "XmlInvalidRootData" : "The data at the root level is invalid.";
        internal static string XmlInvalidStandalone => UsingResourceKeys() ? "XmlInvalidStandalone" : "'standalone' value in declaration must be 'yes' or 'no'.";
        internal static string XmlInvalidStream => UsingResourceKeys() ? "XmlInvalidStream" : "Stream returned by IStreamProvider cannot be null.";
        internal static string XmlInvalidSurrogate => UsingResourceKeys() ? "XmlInvalidSurrogate" : "Surrogate char '0x{0}' not valid. Surrogate chars range from 0x10000 to 0x10FFFF.";
        internal static string XmlInvalidUTF8Bytes => UsingResourceKeys() ? "XmlInvalidUTF8Bytes" : "'{0}' contains invalid UTF-8 bytes.";
        internal static string XmlInvalidUniqueId => UsingResourceKeys() ? "XmlInvalidUniqueId" : "UniqueId cannot be zero length.";
        internal static string XmlInvalidVersion => UsingResourceKeys() ? "XmlInvalidVersion" : "XML version must be '1.0'.";
        internal static string XmlInvalidWriteState => UsingResourceKeys() ? "XmlInvalidWriteState" : "'{0}' cannot be called while WriteState is '{1}'.";
        internal static string XmlInvalidXmlByte => UsingResourceKeys() ? "XmlInvalidXmlByte" : "The byte 0x{0} is not valid at this location.";
        internal static string XmlInvalidXmlSpace => UsingResourceKeys() ? "XmlInvalidXmlSpace" : "'{0}' is not a valid xml:space value. Valid values are 'default' and 'preserve'.";
        internal static string XmlKeyAlreadyExists => UsingResourceKeys() ? "XmlKeyAlreadyExists" : "The specified key already exists in the dictionary.";
        internal static string XmlLineInfo => UsingResourceKeys() ? "XmlLineInfo" : "Line {0}, position {1}.";
        internal static string XmlMalformedDecl => UsingResourceKeys() ? "XmlMalformedDecl" : "Malformed XML declaration.";
        internal static string XmlMaxArrayLengthExceeded => UsingResourceKeys() ? "XmlMaxArrayLengthExceeded" : "The maximum array length quota ({0}) has been exceeded while reading XML data. This quota may be increased by changing the MaxArrayLength property on the XmlDictionaryReaderQuotas object used when creating the XML reader.";
        internal static string XmlMaxArrayLengthOrMaxItemsQuotaExceeded => UsingResourceKeys() ? "XmlMaxArrayLengthOrMaxItemsQuotaExceeded" : "The maximum array length quota ({0}) or the maximum items in object graph quota has been exceeded while reading XML data. These quotas may be increased by changing the MaxArrayLength property on XmlDictionaryReaderQuotas or the MaxItemsInObjectGraph setting.";
        internal static string XmlMaxBytesPerReadExceeded => UsingResourceKeys() ? "XmlMaxBytesPerReadExceeded" : "The 'maximum bytes per Read operation' quota ({0}) has been exceeded while reading XML data. Long element start tags (consisting of the element name, attribute names and attribute values) may trigger this quota. This quota may be increased by changing the MaxBytesPerRead property on the XmlDictionaryReaderQuotas object used when creating the XML reader.";
        internal static string XmlMaxDepthExceeded => UsingResourceKeys() ? "XmlMaxDepthExceeded" : "The maximum read depth ({0}) has been exceeded because XML data being read has more levels of nesting than is allowed by the quota. This quota may be increased by changing the MaxDepth property on the XmlDictionaryReaderQuotas object used when creating the XML reader.";
        internal static string XmlMaxNameTableCharCountExceeded => UsingResourceKeys() ? "XmlMaxNameTableCharCountExceeded" : "The maximum nametable character count quota ({0}) has been exceeded while reading XML data. The nametable is a data structure used to store strings encountered during XML processing - long XML documents with non-repeating element names, attribute names and attribute values may trigger this quota. This quota may be increased by changing the MaxNameTableCharCount property on the XmlDictionaryReaderQuotas object used when creating the XML reader.";
        internal static string XmlMaxStringContentLengthExceeded => UsingResourceKeys() ? "XmlMaxStringContentLengthExceeded" : "The maximum string content length quota ({0}) has been exceeded while reading XML data. This quota may be increased by changing the MaxStringContentLength property on the XmlDictionaryReaderQuotas object used when creating the XML reader.";
        internal static string XmlMethodNotSupported => UsingResourceKeys() ? "XmlMethodNotSupported" : "This XmlWriter implementation does not support the '{0}' method.";
        internal static string XmlMissingLowSurrogate => UsingResourceKeys() ? "XmlMissingLowSurrogate" : "The surrogate pair is invalid. Missing a low surrogate character.";
        internal static string XmlMultipleRootElements => UsingResourceKeys() ? "XmlMultipleRootElements" : "There are multiple root elements.";
        internal static string XmlNamespaceNotFound => UsingResourceKeys() ? "XmlNamespaceNotFound" : "The namespace '{0}' is not defined.";
        internal static string XmlNestedArraysNotSupported => UsingResourceKeys() ? "XmlNestedArraysNotSupported" : "Nested arrays are not supported.";
        internal static string XmlNoRootElement => UsingResourceKeys() ? "XmlNoRootElement" : "The document does not have a root element.";
        internal static string XmlOnlyOneRoot => UsingResourceKeys() ? "XmlOnlyOneRoot" : "Only one root element is permitted per document.";
        internal static string XmlOnlySingleValue => UsingResourceKeys() ? "XmlOnlySingleValue" : "Only a single typed value may be written inside an attribute or content.";
        internal static string XmlOnlyWhitespace => UsingResourceKeys() ? "XmlOnlyWhitespace" : "Only whitespace characters can be written with this method.";
        internal static string XmlPrefixBoundToNamespace => UsingResourceKeys() ? "XmlPrefixBoundToNamespace" : "The prefix '{0}' is bound to the namespace '{1}' and cannot be changed to '{2}'.";
        internal static string XmlProcessingInstructionNotSupported => UsingResourceKeys() ? "XmlProcessingInstructionNotSupported" : "Processing instructions (other than the XML declaration) and DTDs are not supported.";
        internal static string XmlReservedPrefix => UsingResourceKeys() ? "XmlReservedPrefix" : "Prefixes beginning with 'xml' (regardless of casing) are reserved for use by XML.";
        internal static string XmlSpaceBetweenAttributes => UsingResourceKeys() ? "XmlSpaceBetweenAttributes" : "Whitespace must appear between attributes.";
        internal static string XmlSpecificBindingNamespace => UsingResourceKeys() ? "XmlSpecificBindingNamespace" : "The namespace '{1}' can only be bound to the prefix '{0}'.";
        internal static string XmlSpecificBindingPrefix => UsingResourceKeys() ? "XmlSpecificBindingPrefix" : "The prefix '{0}' can only be bound to the namespace '{1}'.";
        internal static string XmlStartElementExpected => UsingResourceKeys() ? "XmlStartElementExpected" : "Start element expected. Found {0}.";
        internal static string XmlStartElementLocalNameNsExpected => UsingResourceKeys() ? "XmlStartElementLocalNameNsExpected" : "Start element '{0}' from namespace '{1}' expected. Found {2}.";
        internal static string XmlStartElementNameExpected => UsingResourceKeys() ? "XmlStartElementNameExpected" : "Start element '{0}' expected. Found {1}.";
        internal static string XmlTagMismatch => UsingResourceKeys() ? "XmlTagMismatch" : "Start element '{0}' does not match end element '{1}'.";
        internal static string XmlTokenExpected => UsingResourceKeys() ? "XmlTokenExpected" : "The token '{0}' was expected but found '{1}'.";
        internal static string XmlUndefinedPrefix => UsingResourceKeys() ? "XmlUndefinedPrefix" : "The prefix '{0}' is not defined.";
        internal static string XmlUnexpectedEndElement => UsingResourceKeys() ? "XmlUnexpectedEndElement" : "No matching start tag for end element.";
        internal static string XmlUnexpectedEndOfFile => UsingResourceKeys() ? "XmlUnexpectedEndOfFile" : "Unexpected end of file. Following elements are not closed: {0}.";
        internal static string XmlWriterClosed => UsingResourceKeys() ? "XmlWriterClosed" : "The XmlWriter is closed.";
        internal static string NetWasm_DataContractExportUnsupported => UsingResourceKeys() ? "NetWasm_DataContractExportUnsupported" : "Exporting data contracts needs reflection over CLR types, which is not available on NetWasm.";
        internal static string NetWasm_DataContractJsonKnownTypeUnsupported => UsingResourceKeys() ? "NetWasm_DataContractJsonKnownTypeUnsupported" : "DataContractJsonSerializer expands the known type '{0}' through reflection, which is not available on NetWasm.";
        internal static string NetWasm_DataContractSerializerUnsupported => UsingResourceKeys() ? "NetWasm_DataContractSerializerUnsupported" : "Reading and writing with DataContractSerializer or DataContractJsonSerializer needs reflection-based data contracts, which are not available on NetWasm; XmlObjectSerializer subclasses and the XML and JSON dictionary readers and writers are available.";
    }
}
