// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime's System.Text.Json Strings.resx (11.0.0).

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

        internal static string ArrayDepthTooLarge => UsingResourceKeys() ? "ArrayDepthTooLarge" : "The maximum configured depth of {0} has been exceeded. Cannot read next JSON array.";
        internal static string CallFlushToAvoidDataLoss => UsingResourceKeys() ? "CallFlushToAvoidDataLoss" : "The JSON writer needs to be flushed before getting the current state. There are {0} bytes that have not been committed to the output.";
        internal static string CannotReadIncompleteUTF16 => UsingResourceKeys() ? "CannotReadIncompleteUTF16" : "Cannot read incomplete UTF-16 JSON text as string with missing low surrogate.";
        internal static string CannotReadInvalidUTF16 => UsingResourceKeys() ? "CannotReadInvalidUTF16" : "Cannot read invalid UTF-16 JSON text as string. Invalid surrogate value: '{0}'.";
        internal static string CannotStartObjectArrayAfterPrimitiveOrClose => UsingResourceKeys() ? "CannotStartObjectArrayAfterPrimitiveOrClose" : "Cannot write the start of an object/array after a single JSON value or outside of an existing closed object/array. Current token type is '{0}'.";
        internal static string CannotStartObjectArrayWithoutProperty => UsingResourceKeys() ? "CannotStartObjectArrayWithoutProperty" : "Cannot write the start of an object or array without a property name. Current token type is '{0}'.";
        internal static string CannotTranscodeInvalidUtf8 => UsingResourceKeys() ? "CannotTranscodeInvalidUtf8" : "Cannot transcode invalid UTF-8 JSON text to UTF-16 string.";
        internal static string CannotDecodeInvalidBase64 => UsingResourceKeys() ? "CannotDecodeInvalidBase64" : "Cannot decode JSON text that is not encoded as valid Base64 to bytes.";
        internal static string CannotTranscodeInvalidUtf16 => UsingResourceKeys() ? "CannotTranscodeInvalidUtf16" : "Cannot transcode invalid UTF-16 string to UTF-8 JSON text.";
        internal static string CannotEncodeInvalidUTF16 => UsingResourceKeys() ? "CannotEncodeInvalidUTF16" : "Cannot encode invalid UTF-16 text as JSON. Invalid surrogate value: '{0}'.";
        internal static string CannotEncodeInvalidUTF8 => UsingResourceKeys() ? "CannotEncodeInvalidUTF8" : "Cannot encode invalid UTF-8 text as JSON. Invalid input: '{0}'.";
        internal static string CannotWritePropertyWithinArray => UsingResourceKeys() ? "CannotWritePropertyWithinArray" : "Cannot write a JSON property within an array or as the first JSON token. Current token type is '{0}'.";
        internal static string CannotWritePropertyAfterProperty => UsingResourceKeys() ? "CannotWritePropertyAfterProperty" : "Cannot write a JSON property name following another property name. A JSON value is missing.";
        internal static string CannotWriteValueAfterPrimitiveOrClose => UsingResourceKeys() ? "CannotWriteValueAfterPrimitiveOrClose" : "Cannot write a JSON value after a single JSON value or outside of an existing closed object/array. Current token type is '{0}'.";
        internal static string CannotWriteValueWithinObject => UsingResourceKeys() ? "CannotWriteValueWithinObject" : "Cannot write a JSON value within an object without a property name. Current token type is '{0}'.";
        internal static string DepthTooLarge => UsingResourceKeys() ? "DepthTooLarge" : "CurrentDepth ({0}) is equal to or larger than the maximum allowed depth of {1}. Cannot write the next JSON object or array.";
        internal static string DestinationTooShort => UsingResourceKeys() ? "DestinationTooShort" : "Destination is too short.";
        internal static string EmptyJsonIsInvalid => UsingResourceKeys() ? "EmptyJsonIsInvalid" : "Writing an empty JSON payload (excluding comments) is invalid.";
        internal static string EndOfCommentNotFound => UsingResourceKeys() ? "EndOfCommentNotFound" : "Expected end of comment, but instead reached end of data.";
        internal static string EndOfStringNotFound => UsingResourceKeys() ? "EndOfStringNotFound" : "Expected end of string, but instead reached end of data.";
        internal static string ExpectedEndAfterSingleJson => UsingResourceKeys() ? "ExpectedEndAfterSingleJson" : "'{0}' is invalid after a single JSON value. Expected end of data.";
        internal static string ExpectedEndOfDigitNotFound => UsingResourceKeys() ? "ExpectedEndOfDigitNotFound" : "'{0}' is an invalid end of a number. Expected a delimiter.";
        internal static string ExpectedFalse => UsingResourceKeys() ? "ExpectedFalse" : "'{0}' is an invalid JSON literal. Expected the literal 'false'.";
        internal static string ExpectedJsonTokens => UsingResourceKeys() ? "ExpectedJsonTokens" : "The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is true.";
        internal static string ExpectedOneCompleteToken => UsingResourceKeys() ? "ExpectedOneCompleteToken" : "The input does not contain any complete JSON tokens. Expected the input to have at least one valid, complete, JSON token.";
        internal static string ExpectedNextDigitEValueNotFound => UsingResourceKeys() ? "ExpectedNextDigitEValueNotFound" : "'{0}' is an invalid end of a number. Expected 'E' or 'e'.";
        internal static string ExpectedNull => UsingResourceKeys() ? "ExpectedNull" : "'{0}' is an invalid JSON literal. Expected the literal 'null'.";
        internal static string ExpectedSeparatorAfterPropertyNameNotFound => UsingResourceKeys() ? "ExpectedSeparatorAfterPropertyNameNotFound" : "'{0}' is invalid after a property name. Expected a ':'.";
        internal static string ExpectedStartOfPropertyNotFound => UsingResourceKeys() ? "ExpectedStartOfPropertyNotFound" : "'{0}' is an invalid start of a property name. Expected a '\"'.";
        internal static string ExpectedStartOfPropertyOrValueNotFound => UsingResourceKeys() ? "ExpectedStartOfPropertyOrValueNotFound" : "Expected start of a property name or value, but instead reached end of data.";
        internal static string ExpectedStartOfValueNotFound => UsingResourceKeys() ? "ExpectedStartOfValueNotFound" : "'{0}' is an invalid start of a value.";
        internal static string ExpectedTrue => UsingResourceKeys() ? "ExpectedTrue" : "'{0}' is an invalid JSON literal. Expected the literal 'true'.";
        internal static string ExpectedValueAfterPropertyNameNotFound => UsingResourceKeys() ? "ExpectedValueAfterPropertyNameNotFound" : "Expected a value, but instead reached end of data.";
        internal static string FailedToGetLargerSpan => UsingResourceKeys() ? "FailedToGetLargerSpan" : "The 'IBufferWriter' could not provide an output buffer that is large enough to continue writing.";
        internal static string FoundInvalidCharacter => UsingResourceKeys() ? "FoundInvalidCharacter" : "'{0}' is invalid after a value. Expected either ',', '}}', or ']'.";
        internal static string InvalidCast => UsingResourceKeys() ? "InvalidCast" : "Cannot get the value of a token type '{0}' as a {1}.";
        internal static string InvalidCharacterAfterEscapeWithinString => UsingResourceKeys() ? "InvalidCharacterAfterEscapeWithinString" : "'{0}' is an invalid escapable character within a JSON string. The string should be correctly escaped.";
        internal static string InvalidCharacterWithinString => UsingResourceKeys() ? "InvalidCharacterWithinString" : "'{0}' is invalid within a JSON string. The string should be correctly escaped.";
        internal static string UnsupportedEnumIdentifier => UsingResourceKeys() ? "UnsupportedEnumIdentifier" : "Enum type '{0}' uses unsupported identifier '{1}'. It must not be null nor contain leading or trailing whitespace. Flags enums must additionally not be empty nor contain commas.";
        internal static string InvalidEndOfJsonNonPrimitive => UsingResourceKeys() ? "InvalidEndOfJsonNonPrimitive" : "'{0}' is an invalid token type for the end of the JSON payload. Expected either 'EndArray' or 'EndObject'.";
        internal static string InvalidHexCharacterWithinString => UsingResourceKeys() ? "InvalidHexCharacterWithinString" : "'{0}' is not a hex digit following '\\u' within a JSON string. The string should be correctly escaped.";
        internal static string JsonDocumentDoesNotSupportComments => UsingResourceKeys() ? "JsonDocumentDoesNotSupportComments" : "Comments cannot be stored in a JsonDocument, only the Skip and Disallow comment handling modes are supported.";
        internal static string JsonElementHasWrongType => UsingResourceKeys() ? "JsonElementHasWrongType" : "The requested operation requires an element of type '{0}', but the target element has type '{1}'.";
        internal static string JsonElementDeepEqualsInsufficientExecutionStack => UsingResourceKeys() ? "JsonElementDeepEqualsInsufficientExecutionStack" : "Insufficient stack to continue executing 'JsonElement.DeepEquals'. This can happen either because the 'JsonElement' values are too deep or 'DeepEquals' is being called too deep in the stack.";
        internal static string JsonNumberExponentTooLarge => UsingResourceKeys() ? "JsonNumberExponentTooLarge" : "The exponent value in the specified JSON number is too large.";
        internal static string DefaultTypeInfoResolverImmutable => UsingResourceKeys() ? "DefaultTypeInfoResolverImmutable" : "Cannot add callbacks to the 'Modifiers' property after the resolver has been used for the first time.";
        internal static string TypeInfoResolverChainImmutable => UsingResourceKeys() ? "TypeInfoResolverChainImmutable" : "The specified IJsonTypeInfoResolver chain cannot be modified.";
        internal static string TypeInfoImmutable => UsingResourceKeys() ? "TypeInfoImmutable" : "This JsonTypeInfo instance is marked read-only or has already been used in serialization or deserialization.";
        internal static string MaxDepthMustBePositive => UsingResourceKeys() ? "MaxDepthMustBePositive" : "Max depth must be positive.";
        internal static string CommentHandlingMustBeValid => UsingResourceKeys() ? "CommentHandlingMustBeValid" : "The JsonCommentHandling enum must be set to one of the supported values.";
        internal static string MismatchedObjectArray => UsingResourceKeys() ? "MismatchedObjectArray" : "'{0}' is invalid without a matching open.";
        internal static string CannotWriteEndAfterProperty => UsingResourceKeys() ? "CannotWriteEndAfterProperty" : "'{0}' is invalid following a property name.";
        internal static string ObjectDepthTooLarge => UsingResourceKeys() ? "ObjectDepthTooLarge" : "The maximum configured depth of {0} has been exceeded. Cannot read next JSON object.";
        internal static string PropertyNameTooLarge => UsingResourceKeys() ? "PropertyNameTooLarge" : "The JSON property name of length {0} is too large and not supported.";
        internal static string RequiredDigitNotFoundAfterDecimal => UsingResourceKeys() ? "RequiredDigitNotFoundAfterDecimal" : "'{0}' is invalid within a number, immediately after a decimal point ('.'). Expected a digit ('0'-'9').";
        internal static string RequiredDigitNotFoundAfterSign => UsingResourceKeys() ? "RequiredDigitNotFoundAfterSign" : "'{0}' is invalid within a number, immediately after a sign character ('+' or '-'). Expected a digit ('0'-'9').";
        internal static string RequiredDigitNotFoundEndOfData => UsingResourceKeys() ? "RequiredDigitNotFoundEndOfData" : "Expected a digit ('0'-'9'), but instead reached end of data.";
        internal static string SpecialNumberValuesNotSupported => UsingResourceKeys() ? "SpecialNumberValuesNotSupported" : ".NET number values such as positive and negative infinity cannot be written as valid JSON. To make it work when using 'JsonSerializer', consider specifying 'JsonNumberHandling.AllowNamedFloatingPointLiterals' (see https://learn.microsoft.com/dotnet/api/system.text.json.serialization.jsonnumberhandling).";
        internal static string ValueTooLarge => UsingResourceKeys() ? "ValueTooLarge" : "The JSON value of length {0} is too large and not supported.";
        internal static string ZeroDepthAtEnd => UsingResourceKeys() ? "ZeroDepthAtEnd" : "Expected depth to be zero at the end of the JSON payload. There is an open JSON object or array that should be closed.";
        internal static string DeserializeUnableToConvertValue => UsingResourceKeys() ? "DeserializeUnableToConvertValue" : "The JSON value could not be converted to {0}.";
        internal static string DeserializeWrongType => UsingResourceKeys() ? "DeserializeWrongType" : "The specified type {0} must derive from the specific value's type {1}.";
        internal static string SerializationInvalidBufferSize => UsingResourceKeys() ? "SerializationInvalidBufferSize" : "The value must be greater than zero.";
        internal static string BufferWriterAdvancedTooFar => UsingResourceKeys() ? "BufferWriterAdvancedTooFar" : "Cannot advance past the end of the buffer, which has a size of {0}.";
        internal static string InvalidComparison => UsingResourceKeys() ? "InvalidComparison" : "Cannot compare the value of a token type '{0}' to text.";
        internal static string UnsupportedFormat => UsingResourceKeys() ? "UnsupportedFormat" : "The JSON value is not in a supported {0} format.";
        internal static string ExpectedStartOfPropertyOrValueAfterComment => UsingResourceKeys() ? "ExpectedStartOfPropertyOrValueAfterComment" : "'{0}' is an invalid start of a property name or value, after a comment.";
        internal static string TrailingCommaNotAllowedBeforeArrayEnd => UsingResourceKeys() ? "TrailingCommaNotAllowedBeforeArrayEnd" : "The JSON array contains a trailing comma at the end which is not supported in this mode. Change the reader options.";
        internal static string TrailingCommaNotAllowedBeforeObjectEnd => UsingResourceKeys() ? "TrailingCommaNotAllowedBeforeObjectEnd" : "The JSON object contains a trailing comma at the end which is not supported in this mode. Change the reader options.";
        internal static string SerializerOptionsReadOnly => UsingResourceKeys() ? "SerializerOptionsReadOnly" : "This JsonSerializerOptions instance is read-only or has already been used in serialization or deserialization.";
        internal static string SerializerOptions_InvalidChainedResolver => UsingResourceKeys() ? "SerializerOptions_InvalidChainedResolver" : "Cannot insert the values of 'TypeInfoResolver' or 'TypeInfoResolverChain' to 'TypeInfoResolverChain'.";
        internal static string StreamNotWritable => UsingResourceKeys() ? "StreamNotWritable" : "Stream is not writable.";
        internal static string CannotWriteCommentWithEmbeddedDelimiter => UsingResourceKeys() ? "CannotWriteCommentWithEmbeddedDelimiter" : "Cannot write a comment value which contains the end of comment delimiter.";
        internal static string SerializerPropertyNameConflict => UsingResourceKeys() ? "SerializerPropertyNameConflict" : "The JSON property name for '{0}.{1}' collides with another property.";
        internal static string SerializerPropertyNameNull => UsingResourceKeys() ? "SerializerPropertyNameNull" : "The JSON property name for '{0}.{1}' cannot be null.";
        internal static string SerializationDataExtensionPropertyInvalid => UsingResourceKeys() ? "SerializationDataExtensionPropertyInvalid" : "The extension data property '{0}.{1}' is invalid. It must implement 'IDictionary<string, JsonElement>' or 'IDictionary<string, object>', or be 'JsonObject'.";
        internal static string PropertyTypeNotNullable => UsingResourceKeys() ? "PropertyTypeNotNullable" : "The property type '{0}' does not support null values and therefore cannot be marked as nullable.";
        internal static string SerializationDuplicateTypeAttribute => UsingResourceKeys() ? "SerializationDuplicateTypeAttribute" : "The type '{0}' cannot have more than one member that has the attribute '{1}'.";
        internal static string ExtensionDataConflictsWithUnmappedMemberHandling => UsingResourceKeys() ? "ExtensionDataConflictsWithUnmappedMemberHandling" : "The type '{0}' is marked 'JsonUnmappedMemberHandling.Disallow' which conflicts with extension data property '{1}'.";
        internal static string SerializationNotSupportedType => UsingResourceKeys() ? "SerializationNotSupportedType" : "The type '{0}' is not supported.";
        internal static string TypeRequiresAsyncSerialization => UsingResourceKeys() ? "TypeRequiresAsyncSerialization" : "The type '{0}' can only be serialized using async serialization methods.";
        internal static string InvalidCharacterAtStartOfComment => UsingResourceKeys() ? "InvalidCharacterAtStartOfComment" : "'{0}' is invalid after '/' at the beginning of the comment. Expected either '/' or '*'.";
        internal static string UnexpectedEndOfDataWhileReadingComment => UsingResourceKeys() ? "UnexpectedEndOfDataWhileReadingComment" : "Unexpected end of data while reading a comment.";
        internal static string CannotSkip => UsingResourceKeys() ? "CannotSkip" : "Cannot skip tokens on partial JSON. Either get the whole payload and create a Utf8JsonReader instance where isFinalBlock is true or call TrySkip.";
        internal static string NotEnoughData => UsingResourceKeys() ? "NotEnoughData" : "There is not enough data to read through the entire JSON array or object.";
        internal static string UnexpectedEndOfLineSeparator => UsingResourceKeys() ? "UnexpectedEndOfLineSeparator" : "Found invalid line or paragraph separator character while reading a comment.";
        internal static string JsonSerializerDoesNotSupportComments => UsingResourceKeys() ? "JsonSerializerDoesNotSupportComments" : "Comments cannot be stored when deserializing objects, only the Skip and Disallow comment handling modes are supported.";
        internal static string DeserializeNoConstructor => UsingResourceKeys() ? "DeserializeNoConstructor" : "Deserialization of types without a parameterless constructor, a singular parameterized constructor, or a parameterized constructor annotated with '{0}' is not supported. Type '{1}'.";
        internal static string DeserializeInterfaceOrAbstractType => UsingResourceKeys() ? "DeserializeInterfaceOrAbstractType" : "Deserialization of interface or abstract types is not supported. Type '{0}'.";
        internal static string DeserializationMustSpecifyTypeDiscriminator => UsingResourceKeys() ? "DeserializationMustSpecifyTypeDiscriminator" : "The JSON payload for polymorphic interface or abstract type '{0}' must specify a type discriminator.";
        internal static string SerializationConverterOnAttributeNotCompatible => UsingResourceKeys() ? "SerializationConverterOnAttributeNotCompatible" : "The converter specified on '{0}' is not compatible with the type '{1}'.";
        internal static string SerializationConverterOnAttributeOpenGenericNotCompatible => UsingResourceKeys() ? "SerializationConverterOnAttributeOpenGenericNotCompatible" : "The open generic converter type '{1}' specified on '{0}' cannot be instantiated because the target type is not a generic type with a matching number of type parameters.";
        internal static string SerializationConverterOnAttributeInvalid => UsingResourceKeys() ? "SerializationConverterOnAttributeInvalid" : "The converter specified on '{0}' does not derive from JsonConverter or have a public parameterless constructor.";
        internal static string SerializationConverterRead => UsingResourceKeys() ? "SerializationConverterRead" : "The converter '{0}' read too much or not enough.";
        internal static string SerializationConverterNotCompatible => UsingResourceKeys() ? "SerializationConverterNotCompatible" : "The converter '{0}' is not compatible with the type '{1}'.";
        internal static string ResolverTypeNotCompatible => UsingResourceKeys() ? "ResolverTypeNotCompatible" : "The IJsonTypeInfoResolver returned an incompatible JsonTypeInfo instance of type '{0}', expected type '{1}'.";
        internal static string ResolverTypeInfoOptionsNotCompatible => UsingResourceKeys() ? "ResolverTypeInfoOptionsNotCompatible" : "The IJsonTypeInfoResolver returned a JsonTypeInfo instance whose JsonSerializerOptions setting does not match the provided argument.";
        internal static string SerializationConverterWrite => UsingResourceKeys() ? "SerializationConverterWrite" : "The converter '{0}' wrote too much or not enough.";
        internal static string NamingPolicyReturnNull => UsingResourceKeys() ? "NamingPolicyReturnNull" : "The naming policy '{0}' cannot return null.";
        internal static string SerializationDuplicateAttribute => UsingResourceKeys() ? "SerializationDuplicateAttribute" : "The attribute '{0}' cannot exist more than once on '{1}'.";
        internal static string SerializeUnableToSerialize => UsingResourceKeys() ? "SerializeUnableToSerialize" : "The object or value could not be serialized.";
        internal static string SerializerCycleDetected => UsingResourceKeys() ? "SerializerCycleDetected" : "A possible object cycle was detected. This can either be due to a cycle or if the object depth is larger than the maximum allowed depth of {0}. Consider using ReferenceHandler.Preserve on JsonSerializerOptions to support cycles.";
        internal static string InvalidLeadingZeroInNumber => UsingResourceKeys() ? "InvalidLeadingZeroInNumber" : "Invalid leading zero before '{0}'.";
        internal static string MetadataCannotParsePreservedObjectToImmutable => UsingResourceKeys() ? "MetadataCannotParsePreservedObjectToImmutable" : "Cannot parse a JSON object containing metadata properties like '$id' or '$type' into an array or immutable collection type. Type '{0}'.";
        internal static string MetadataDuplicateIdFound => UsingResourceKeys() ? "MetadataDuplicateIdFound" : "The value of the '$id' metadata property '{0}' conflicts with an existing identifier.";
        internal static string MetadataIdCannotBeCombinedWithRef => UsingResourceKeys() ? "MetadataIdCannotBeCombinedWithRef" : "The metadata property '$id' cannot be used together with '$ref' metadata properties.";
        internal static string MetadataInvalidReferenceToValueType => UsingResourceKeys() ? "MetadataInvalidReferenceToValueType" : "Invalid reference to value type '{0}'.";
        internal static string MetadataInvalidTokenAfterValues => UsingResourceKeys() ? "MetadataInvalidTokenAfterValues" : "The '$values' metadata property must be a JSON array. Current token type is '{0}'.";
        internal static string MetadataPreservedArrayFailed => UsingResourceKeys() ? "MetadataPreservedArrayFailed" : "Deserialization failed for one of these reasons:\n1. {0}\n2. {1}";
        internal static string MetadataInvalidPropertyInArrayMetadata => UsingResourceKeys() ? "MetadataInvalidPropertyInArrayMetadata" : "A JSON object containing metadata for a nested array includes a non-metadata property '{0}'.";
        internal static string MetadataStandaloneValuesProperty => UsingResourceKeys() ? "MetadataStandaloneValuesProperty" : "A '$values' metadata property must always be preceded by other metadata properties, such as '$id' or '$type'.";
        internal static string MetadataReferenceCannotContainOtherProperties => UsingResourceKeys() ? "MetadataReferenceCannotContainOtherProperties" : "A JSON object that contains a '$ref' metadata property must not contain any other properties.";
        internal static string MetadataReferenceNotFound => UsingResourceKeys() ? "MetadataReferenceNotFound" : "Reference '{0}' was not found.";
        internal static string MetadataValueWasNotString => UsingResourceKeys() ? "MetadataValueWasNotString" : "The '$id', '$ref' or '$type' metadata properties must be JSON strings. Current token type is '{0}'.";
        internal static string MetadataInvalidPropertyWithLeadingDollarSign => UsingResourceKeys() ? "MetadataInvalidPropertyWithLeadingDollarSign" : "Properties that start with '$' are not allowed in types that support metadata. Either replace the character or disable reference preservation and polymorphic deserialization.";
        internal static string MetadataUnexpectedProperty => UsingResourceKeys() ? "MetadataUnexpectedProperty" : "The metadata property is either not supported by the type or is not the first property in the deserialized JSON object.";
        internal static string UnmappedJsonProperty => UsingResourceKeys() ? "UnmappedJsonProperty" : "The JSON property '{0}' could not be mapped to any .NET member contained in type '{1}'.";
        internal static string DuplicateMetadataProperty => UsingResourceKeys() ? "DuplicateMetadataProperty" : "Deserialized object contains a duplicate '{0}' metadata property.";
        internal static string MultipleMembersBindWithConstructorParameter => UsingResourceKeys() ? "MultipleMembersBindWithConstructorParameter" : "Members '{0}' and '{1}' on type '{2}' cannot both bind with parameter '{3}' in the deserialization constructor.";
        internal static string ConstructorParamIncompleteBinding => UsingResourceKeys() ? "ConstructorParamIncompleteBinding" : "Each parameter in the deserialization constructor on type '{0}' must bind to an object property or field on deserialization. Each parameter name and type must match with a property or field on the object. Fields are only considered when 'JsonSerializerOptions.IncludeFields' is enabled. The name match can be case-insensitive.";
        internal static string ObjectWithParameterizedCtorRefMetadataNotSupported => UsingResourceKeys() ? "ObjectWithParameterizedCtorRefMetadataNotSupported" : "Reference metadata is not supported when deserializing constructor parameters. See type '{0}'.";
        internal static string SerializerConverterFactoryReturnsNull => UsingResourceKeys() ? "SerializerConverterFactoryReturnsNull" : "The converter '{0}' cannot return a null value.";
        internal static string SerializationNotSupportedParentType => UsingResourceKeys() ? "SerializationNotSupportedParentType" : "The unsupported member type is located on type '{0}'.";
        internal static string ExtensionDataCannotBindToCtorParam => UsingResourceKeys() ? "ExtensionDataCannotBindToCtorParam" : "The extension data property '{0}' on type '{1}' cannot bind with a parameter in the deserialization constructor.";
        internal static string BufferMaximumSizeExceeded => UsingResourceKeys() ? "BufferMaximumSizeExceeded" : "Cannot allocate a buffer of size {0}.";
        internal static string CannotSerializeInvalidType => UsingResourceKeys() ? "CannotSerializeInvalidType" : "The type '{0}' is invalid for serialization or deserialization because it is a pointer type, is a ref struct, or contains generic parameters that have not been replaced by specific types.";
        internal static string SerializeTypeInstanceNotSupported => UsingResourceKeys() ? "SerializeTypeInstanceNotSupported" : "Serialization and deserialization of '{0}' instances is not supported.";
        internal static string JsonIncludeOnInaccessibleProperty => UsingResourceKeys() ? "JsonIncludeOnInaccessibleProperty" : "The property '{0}' on type '{1}' which is annotated with 'JsonIncludeAttribute' is not accesible by the source generator.";
        internal static string CannotSerializeInvalidMember => UsingResourceKeys() ? "CannotSerializeInvalidMember" : "The type '{0}' of property '{1}' on type '{2}' is invalid for serialization or deserialization because it is a pointer type, is a ref struct, or contains generic parameters that have not been replaced by specific types.";
        internal static string CannotPopulateCollection => UsingResourceKeys() ? "CannotPopulateCollection" : "The collection type '{0}' is abstract, an interface, or is read only, and could not be instantiated and populated.";
        internal static string ConstructorContainsNullParameterNames => UsingResourceKeys() ? "ConstructorContainsNullParameterNames" : "The deserialization constructor for type '{0}' contains parameters with null names. This might happen because the parameter names have been trimmed by ILLink. Consider using the source generated serializer instead.";
        internal static string DefaultIgnoreConditionAlreadySpecified => UsingResourceKeys() ? "DefaultIgnoreConditionAlreadySpecified" : "'IgnoreNullValues' and 'DefaultIgnoreCondition' cannot both be set to non-default values.";
        internal static string DefaultIgnoreConditionInvalid => UsingResourceKeys() ? "DefaultIgnoreConditionInvalid" : "The value cannot be 'JsonIgnoreCondition.Always'.";
        internal static string DictionaryKeyTypeNotSupported => UsingResourceKeys() ? "DictionaryKeyTypeNotSupported" : "The type '{0}' is not a supported dictionary key using converter of type '{1}'. Custom converters can add support for dictionary key serialization by overriding the 'ReadAsPropertyName' and 'WriteAsPropertyName' methods.";
        internal static string IgnoreConditionOnValueTypeInvalid => UsingResourceKeys() ? "IgnoreConditionOnValueTypeInvalid" : "The ignore condition 'JsonIgnoreCondition.WhenWritingNull' is not valid on value-type member '{0}' on type '{1}'. Consider using 'JsonIgnoreCondition.WhenWritingDefault'.";
        internal static string NumberHandlingOnPropertyInvalid => UsingResourceKeys() ? "NumberHandlingOnPropertyInvalid" : "'JsonNumberHandlingAttribute' is only valid on a number or a collection of numbers when applied to a property or field. See member '{0}' on type '{1}'.";
        internal static string ConverterCanConvertMultipleTypes => UsingResourceKeys() ? "ConverterCanConvertMultipleTypes" : "The converter '{0}' handles type '{1}' but is being asked to convert type '{2}'. Either create a separate converter for type '{2}' or change the converter's 'CanConvert' method to only return 'true' for a single type.";
        internal static string MetadataReferenceOfTypeCannotBeAssignedToType => UsingResourceKeys() ? "MetadataReferenceOfTypeCannotBeAssignedToType" : "The object with reference id '{0}' of type '{1}' cannot be assigned to the type '{2}'.";
        internal static string DeserializeUnableToAssignValue => UsingResourceKeys() ? "DeserializeUnableToAssignValue" : "Unable to cast object of type '{0}' to type '{1}'.";
        internal static string DeserializeUnableToAssignNull => UsingResourceKeys() ? "DeserializeUnableToAssignNull" : "Unable to assign 'null' to the property or field of type '{0}'.";
        internal static string SerializerConverterFactoryReturnsJsonConverterFactory => UsingResourceKeys() ? "SerializerConverterFactoryReturnsJsonConverterFactory" : "The converter '{0}' cannot return an instance of JsonConverterFactory.";
        internal static string SerializerConverterFactoryInvalidArgument => UsingResourceKeys() ? "SerializerConverterFactoryInvalidArgument" : "The type '{0}' is not supported by the current JsonConverterFactory.";
        internal static string NodeElementWrongType => UsingResourceKeys() ? "NodeElementWrongType" : "The element must be of type '{0}'";
        internal static string NodeElementCannotBeObjectOrArray => UsingResourceKeys() ? "NodeElementCannotBeObjectOrArray" : "The element cannot be an object or array.";
        internal static string NodeAlreadyHasParent => UsingResourceKeys() ? "NodeAlreadyHasParent" : "The node already has a parent.";
        internal static string NodeCycleDetected => UsingResourceKeys() ? "NodeCycleDetected" : "A node cycle was detected.";
        internal static string NodeUnableToConvert => UsingResourceKeys() ? "NodeUnableToConvert" : "A value of type '{0}' cannot be converted to a '{1}'.";
        internal static string NodeUnableToConvertElement => UsingResourceKeys() ? "NodeUnableToConvertElement" : "An element of type '{0}' cannot be converted to a '{1}'.";
        internal static string NodeValueNotAllowed => UsingResourceKeys() ? "NodeValueNotAllowed" : "A JsonNode cannot be used as a value.";
        internal static string NodeWrongType => UsingResourceKeys() ? "NodeWrongType" : "The node must be of type '{0}'.";
        internal static string NodeParentWrongType => UsingResourceKeys() ? "NodeParentWrongType" : "The node must have a parent node of type '{0}'.";
        internal static string NodeDuplicateKey => UsingResourceKeys() ? "NodeDuplicateKey" : "An item with the same key has already been added. Key: {0}";
        internal static string SerializerContextOptionsReadOnly => UsingResourceKeys() ? "SerializerContextOptionsReadOnly" : "JsonSerializerOptions instances cannot be modified once encapsulated by a JsonSerializerContext. Such encapsulation can happen either when calling 'JsonSerializerOptions.AddContext' or when passing the options instance to a JsonSerializerContext constructor.";
        internal static string ConverterForPropertyMustBeValid => UsingResourceKeys() ? "ConverterForPropertyMustBeValid" : "The generic type of the converter for property '{0}.{1}' must match with the specified converter type '{2}'. The converter must not be 'null'.";
        internal static string NoMetadataForType => UsingResourceKeys() ? "NoMetadataForType" : "JsonTypeInfo metadata for type '{0}' was not provided by TypeInfoResolver of type '{1}'. If using source generation, ensure that all root types passed to the serializer have been annotated with 'JsonSerializableAttribute', along with any types that might be serialized polymorphically.";
        internal static string AmbiguousMetadataForType => UsingResourceKeys() ? "AmbiguousMetadataForType" : "Ambiguous matches when resolving JsonTypeInfo metadata for type '{0}': '{1}', '{2}'. Consider either explicitly providing metadata for the type or removing one of its interface implementations.";
        internal static string CollectionIsReadOnly => UsingResourceKeys() ? "CollectionIsReadOnly" : "Collection is read-only.";
        internal static string ArrayIndexNegative => UsingResourceKeys() ? "ArrayIndexNegative" : "Number was less than 0.";
        internal static string ArrayTooSmall => UsingResourceKeys() ? "ArrayTooSmall" : "Destination array was not long enough.";
        internal static string NodeJsonObjectCustomConverterNotAllowedOnExtensionProperty => UsingResourceKeys() ? "NodeJsonObjectCustomConverterNotAllowedOnExtensionProperty" : "A custom converter for JsonObject is not allowed on an extension property.";
        internal static string NoMetadataForTypeProperties => UsingResourceKeys() ? "NoMetadataForTypeProperties" : "TypeInfoResolver '{0}' did not provide property metadata for type '{1}'.";
        internal static string FieldCannotBeVirtual => UsingResourceKeys() ? "FieldCannotBeVirtual" : "A 'field' member cannot be 'virtual'. See arguments for the '{0}' and '{1}' parameters. ";
        internal static string MissingFSharpCoreMember => UsingResourceKeys() ? "MissingFSharpCoreMember" : "Could not locate required member '{0}' from FSharp.Core. This might happen because your application has enabled member-level trimming.";
        internal static string FSharpUnionDuplicateCaseName => UsingResourceKeys() ? "FSharpUnionDuplicateCaseName" : "The F# discriminated union type '{0}' has duplicate case discriminator name '{1}'.";
        internal static string FSharpUnionDuplicateFieldName => UsingResourceKeys() ? "FSharpUnionDuplicateFieldName" : "The F# discriminated union type '{0}' case '{1}' has duplicate field name '{2}'.";
        internal static string FSharpUnionFieldConflictsWithDiscriminator => UsingResourceKeys() ? "FSharpUnionFieldConflictsWithDiscriminator" : "The F# discriminated union type '{0}' has a case field name '{1}' that conflicts with the type discriminator property name '{2}'.";
        internal static string FSharpUnionMissingDiscriminatorProperty => UsingResourceKeys() ? "FSharpUnionMissingDiscriminatorProperty" : "Required type discriminator property '{0}' not found when deserializing F# discriminated union type '{1}'.";
        internal static string Polymorphism_BaseConverterDoesNotSupportMetadata => UsingResourceKeys() ? "Polymorphism_BaseConverterDoesNotSupportMetadata" : "The converter for polymorphic type '{0}' does not support metadata writes or reads.";
        internal static string Polymorphism_DerivedConverterDoesNotSupportMetadata => UsingResourceKeys() ? "Polymorphism_DerivedConverterDoesNotSupportMetadata" : "The converter for derived type '{0}' does not support metadata writes or reads.";
        internal static string Polymorphism_TypeDoesNotSupportPolymorphism => UsingResourceKeys() ? "Polymorphism_TypeDoesNotSupportPolymorphism" : "Specified type '{0}' does not support polymorphism. Polymorphic types cannot be structs, sealed types or System.Object.";
        internal static string Polymorphism_DerivedTypeIsNotSupported => UsingResourceKeys() ? "Polymorphism_DerivedTypeIsNotSupported" : "Specified type '{0}' is not a supported derived type for the polymorphic type '{1}'. Derived types must not be open generic type definitions, must be assignable to the base type and cannot be abstract classes or interfaces unless 'JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor' is specified.";
        internal static string Polymorphism_DerivedTypeIsAlreadySpecified => UsingResourceKeys() ? "Polymorphism_DerivedTypeIsAlreadySpecified" : "The polymorphic type '{0}' has already specified derived type '{1}'.";
        internal static string Polymorphism_OpenGenericDerivedTypeCouldNotBeResolved => UsingResourceKeys() ? "Polymorphism_OpenGenericDerivedTypeCouldNotBeResolved" : "The open generic derived type '{0}' could not be resolved for the polymorphic base type '{1}': {2}.";
        internal static string Polymorphism_OpenGeneric_Reason_NotAssignable => UsingResourceKeys() ? "Polymorphism_OpenGeneric_Reason_NotAssignable" : "the derived type is not assignable to the base type";
        internal static string Polymorphism_OpenGeneric_Reason_UnificationFailed => UsingResourceKeys() ? "Polymorphism_OpenGeneric_Reason_UnificationFailed" : "the base type's arguments do not match the derived type's base specification";
        internal static string Polymorphism_OpenGeneric_Reason_UnboundParameter => UsingResourceKeys() ? "Polymorphism_OpenGeneric_Reason_UnboundParameter" : "the type parameter '{0}' of the derived type is not bound by the base type's arguments";
        internal static string Polymorphism_OpenGeneric_Reason_AmbiguousMatch => UsingResourceKeys() ? "Polymorphism_OpenGeneric_Reason_AmbiguousMatch" : "the derived type matches the base type through multiple ancestors";
        internal static string Polymorphism_OpenGeneric_Reason_ConstraintViolation => UsingResourceKeys() ? "Polymorphism_OpenGeneric_Reason_ConstraintViolation" : "a type argument violates a generic constraint on the derived type";
        internal static string Polymorphism_TypeDicriminatorIdIsAlreadySpecified => UsingResourceKeys() ? "Polymorphism_TypeDicriminatorIdIsAlreadySpecified" : "The polymorphic type '{0}' has already specified a type discriminator '{1}'.";
        internal static string Polymorphism_InferredDerivedTypeIsNotAccessible => UsingResourceKeys() ? "Polymorphism_InferredDerivedTypeIsNotAccessible" : "The inferred derived type '{0}' is less accessible than the polymorphic base type '{1}'. Inferred derived types must be at least as accessible as the base type.";
        internal static string Polymorphism_InferClosedTypePolymorphismOnNonClosedType => UsingResourceKeys() ? "Polymorphism_InferClosedTypePolymorphismOnNonClosedType" : "The type '{0}' enables JsonPolymorphicAttribute.InferClosedTypePolymorphism but is not a closed type, so no derived types can be inferred. Declare the type 'closed' or register its derived types using JsonDerivedTypeAttribute.";
        internal static string Polymorphism_InvalidCustomTypeDiscriminatorPropertyName => UsingResourceKeys() ? "Polymorphism_InvalidCustomTypeDiscriminatorPropertyName" : "The metadata property names '$id', '$ref', and '$values' are reserved and cannot be used as custom type discriminator property names.";
        internal static string Polymorphism_PropertyConflictsWithMetadataPropertyName => UsingResourceKeys() ? "Polymorphism_PropertyConflictsWithMetadataPropertyName" : "The type '{0}' contains property '{1}' that conflicts with an existing metadata property name. Consider either renaming it or ignoring it with JsonIgnoreAttribute.";
        internal static string Polymorphism_ConfigurationDoesNotSpecifyDerivedTypes => UsingResourceKeys() ? "Polymorphism_ConfigurationDoesNotSpecifyDerivedTypes" : "Polymorphic configuration for type '{0}' should specify at least one derived type.";
        internal static string Polymorphism_UnrecognizedTypeDiscriminator => UsingResourceKeys() ? "Polymorphism_UnrecognizedTypeDiscriminator" : "Read unrecognized type discriminator id '{0}'.";
        internal static string Polymorphism_RuntimeTypeNotSupported => UsingResourceKeys() ? "Polymorphism_RuntimeTypeNotSupported" : "Runtime type '{0}' is not supported by polymorphic type '{1}'.";
        internal static string Polymorphism_RuntimeTypeDiamondAmbiguity => UsingResourceKeys() ? "Polymorphism_RuntimeTypeDiamondAmbiguity" : "Runtime type '{0}' has a diamond ambiguity between derived types '{1}' and '{2}' of polymorphic type '{3}'. Consider either removing one of the derived types or removing the 'JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor' setting.";
        internal static string InvalidJsonTypeInfoOperationForKind => UsingResourceKeys() ? "InvalidJsonTypeInfoOperationForKind" : "Invalid JsonTypeInfo operation for JsonTypeInfoKind '{0}'.";
        internal static string OnDeserializingCallbacksNotSupported => UsingResourceKeys() ? "OnDeserializingCallbacksNotSupported" : "The type '{0}' does not support setting OnDeserializing callbacks.";
        internal static string CreateObjectConverterNotCompatible => UsingResourceKeys() ? "CreateObjectConverterNotCompatible" : "The converter for type '{0}' does not support setting 'CreateObject' delegates.";
        internal static string JsonPropertyInfoBoundToDifferentParent => UsingResourceKeys() ? "JsonPropertyInfoBoundToDifferentParent" : "JsonPropertyInfo with name '{0}' for type '{1}' is already bound to different JsonTypeInfo.";
        internal static string JsonSerializerOptionsNoTypeInfoResolverSpecified => UsingResourceKeys() ? "JsonSerializerOptionsNoTypeInfoResolverSpecified" : "JsonSerializerOptions instance must specify a TypeInfoResolver setting before being marked as read-only.";
        internal static string JsonSerializerIsReflectionDisabled => UsingResourceKeys() ? "JsonSerializerIsReflectionDisabled" : "Reflection-based serialization has been disabled for this application. Either use the source generator APIs or explicitly configure the 'JsonSerializerOptions.TypeInfoResolver' property.";
        internal static string JsonPolymorphismOptionsAssociatedWithDifferentJsonTypeInfo => UsingResourceKeys() ? "JsonPolymorphismOptionsAssociatedWithDifferentJsonTypeInfo" : "Parameter already associated with a different JsonTypeInfo instance.";
        internal static string JsonPropertyRequiredAndNotDeserializable => UsingResourceKeys() ? "JsonPropertyRequiredAndNotDeserializable" : "JsonPropertyInfo '{0}' defined in type '{1}' is marked required but does not specify a setter.";
        internal static string JsonPropertyRequiredAndExtensionData => UsingResourceKeys() ? "JsonPropertyRequiredAndExtensionData" : "JsonPropertyInfo '{0}' defined in type '{1}' is marked both as required and as an extension data property. This combination is not supported.";
        internal static string JsonRequiredPropertiesMissing => UsingResourceKeys() ? "JsonRequiredPropertiesMissing" : "JSON deserialization for type '{0}' was missing required properties including: {1}.";
        internal static string ObjectCreationHandlingPopulateNotSupportedByConverter => UsingResourceKeys() ? "ObjectCreationHandlingPopulateNotSupportedByConverter" : "Property '{0}' on type '{1}' is marked with JsonObjectCreationHandling.Populate but it doesn't support populating. This can be either because the property type is immutable or it could use a custom converter.";
        internal static string ObjectCreationHandlingPropertyMustHaveAGetter => UsingResourceKeys() ? "ObjectCreationHandlingPropertyMustHaveAGetter" : "Property '{0}' on type '{1}' is marked with JsonObjectCreationHandling.Populate but it doesn't have a getter.";
        internal static string ObjectCreationHandlingPropertyValueTypeMustHaveASetter => UsingResourceKeys() ? "ObjectCreationHandlingPropertyValueTypeMustHaveASetter" : "Property '{0}' on type '{1}' is marked with JsonObjectCreationHandling.Populate but is a value type that doesn't have a setter.";
        internal static string ObjectCreationHandlingPropertyCannotAllowPolymorphicDeserialization => UsingResourceKeys() ? "ObjectCreationHandlingPropertyCannotAllowPolymorphicDeserialization" : "Property '{0}' on type '{1}' is marked with JsonObjectCreationHandling.Populate but its type allows polymorphic deserialization.";
        internal static string ObjectCreationHandlingPropertyCannotAllowReadOnlyMember => UsingResourceKeys() ? "ObjectCreationHandlingPropertyCannotAllowReadOnlyMember" : "Property '{0}' on type '{1}' is marked with JsonObjectCreationHandling.Populate but it is a read-only member and JsonSerializerOptions has IgnoreReadOnlyProperties or IgnoreReadOnlyFields set.";
        internal static string ObjectCreationHandlingPropertyCannotAllowReferenceHandling => UsingResourceKeys() ? "ObjectCreationHandlingPropertyCannotAllowReferenceHandling" : "JsonObjectCreationHandling.Populate is incompatible with reference handling.";
        internal static string ObjectCreationHandlingPropertyDoesNotSupportParameterizedConstructors => UsingResourceKeys() ? "ObjectCreationHandlingPropertyDoesNotSupportParameterizedConstructors" : "JsonObjectCreationHandling.Populate is currently not supported in types with parameterized constructors.";
        internal static string FormatNumericType => UsingResourceKeys() ? "FormatNumericType" : "Either the JSON value is not in a supported format, or is out of bounds for the {0} type.";
        internal static string InvalidIndentCharacter => UsingResourceKeys() ? "InvalidIndentCharacter" : "Supported indentation characters are space and horizontal tab.";
        internal static string InvalidIndentSize => UsingResourceKeys() ? "InvalidIndentSize" : "Indentation size must be between {0} and {1}.";
        internal static string PipeWriterCanceled => UsingResourceKeys() ? "PipeWriterCanceled" : "PipeWriter.FlushAsync was canceled.";
        internal static string PipeWriter_DoesNotImplementUnflushedBytes => UsingResourceKeys() ? "PipeWriter_DoesNotImplementUnflushedBytes" : "The PipeWriter '{0}' does not implement PipeWriter.UnflushedBytes.";
        internal static string InvalidNewLine => UsingResourceKeys() ? "InvalidNewLine" : "New line can be only \"\\n\" or \"\\r\\n\".";
        internal static string PropertyGetterDisallowNull => UsingResourceKeys() ? "PropertyGetterDisallowNull" : "The property or field '{0}' on type '{1}' doesn't allow getting null values. Consider updating its nullability annotation.";
        internal static string PropertySetterDisallowNull => UsingResourceKeys() ? "PropertySetterDisallowNull" : "The property or field '{0}' on type '{1}' doesn't allow setting null values. Consider updating its nullability annotation.";
        internal static string ConstructorParameterDisallowNull => UsingResourceKeys() ? "ConstructorParameterDisallowNull" : "The constructor parameter '{0}' on type '{1}' doesn't allow null values. Consider updating its nullability annotation.";
        internal static string JsonSchemaExporter_ReferenceHandlerPreserve_NotSupported => UsingResourceKeys() ? "JsonSchemaExporter_ReferenceHandlerPreserve_NotSupported" : "JSON schema generation is not supported for contracts using ReferenceHandler.Preserve.";
        internal static string JsonSchemaExporter_DepthTooLarge => UsingResourceKeys() ? "JsonSchemaExporter_DepthTooLarge" : "The depth of the generated JSON schema exceeds the JsonSerializerOptions.MaxDepth setting.";
        internal static string Arg_WrongType => UsingResourceKeys() ? "Arg_WrongType" : "The value '{0}' is not of type '{1}' and cannot be used in this generic collection.";
        internal static string Arg_ArrayPlusOffTooSmall => UsingResourceKeys() ? "Arg_ArrayPlusOffTooSmall" : "Destination array is not long enough to copy all the items in the collection. Check array index and length.";
        internal static string Arg_RankMultiDimNotSupported => UsingResourceKeys() ? "Arg_RankMultiDimNotSupported" : "Only single dimensional arrays are supported for the requested action.";
        internal static string Arg_NonZeroLowerBound => UsingResourceKeys() ? "Arg_NonZeroLowerBound" : "The lower bound of target array must be zero.";
        internal static string Argument_IncompatibleArrayType => UsingResourceKeys() ? "Argument_IncompatibleArrayType" : "Target array type is not compatible with the type of items in the collection.";
        internal static string Arg_KeyNotFoundWithKey => UsingResourceKeys() ? "Arg_KeyNotFoundWithKey" : "The given key '{0}' was not present in the dictionary.";
        internal static string Argument_AddingDuplicate => UsingResourceKeys() ? "Argument_AddingDuplicate" : "An item with the same key has already been added. Key: {0}";
        internal static string InvalidOperation_ConcurrentOperationsNotSupported => UsingResourceKeys() ? "InvalidOperation_ConcurrentOperationsNotSupported" : "Operations that change non-concurrent collections must have exclusive access. A concurrent update was performed on this collection and corrupted its state. The collection's state is no longer correct.";
        internal static string InvalidOperation_EnumFailedVersion => UsingResourceKeys() ? "InvalidOperation_EnumFailedVersion" : "Collection was modified after the enumerator was instantiated.";
        internal static string ArgumentOutOfRange_Generic_MustBeNonNegative => UsingResourceKeys() ? "ArgumentOutOfRange_Generic_MustBeNonNegative" : "{0} ('{1}') must be a non-negative value.";
        internal static string ArgumentOutOfRange_Generic_MustBeGreaterOrEqual => UsingResourceKeys() ? "ArgumentOutOfRange_Generic_MustBeGreaterOrEqual" : "{0} ('{1}') must be greater than or equal to '{2}'.";
        internal static string ArgumentOutOfRange_Generic_MustBeLessOrEqual => UsingResourceKeys() ? "ArgumentOutOfRange_Generic_MustBeLessOrEqual" : "{0} ('{1}') must be less than or equal to '{2}'.";
        internal static string Arg_HTCapacityOverflow => UsingResourceKeys() ? "Arg_HTCapacityOverflow" : "Hashtable's capacity overflowed and went negative. Check load factor, capacity and the current size of the table.";
        internal static string Argument_InvalidOffLen => UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string CannotWriteWithinString => UsingResourceKeys() ? "CannotWriteWithinString" : "Writing a JSON property or value before writing the final string value segment is not supported.";
        internal static string Arg_MustBeRune => UsingResourceKeys() ? "Arg_MustBeRune" : "Object must be of type Rune.";
        internal static string ArgumentOutOfRange_IndexMustBeLess => UsingResourceKeys() ? "ArgumentOutOfRange_IndexMustBeLess" : "Index was out of range. Must be non-negative and less than the size of the collection.";
        internal static string Argument_DestinationTooShort => UsingResourceKeys() ? "Argument_DestinationTooShort" : "Destination is too short.";
        internal static string Argument_CannotExtractScalar => UsingResourceKeys() ? "Argument_CannotExtractScalar" : "Cannot extract a Unicode scalar value from the specified index in the input.";
        internal static string CannotMixEncodings => UsingResourceKeys() ? "CannotMixEncodings" : "Mixing UTF encodings in a single multi-segment JSON string is not supported. The previous segment's encoding was '{0}' and the current segment's encoding is '{1}'.";
        internal static string DuplicatePropertiesNotAllowed_JsonPropertyInfo => UsingResourceKeys() ? "DuplicatePropertiesNotAllowed_JsonPropertyInfo" : "Duplicate property '{0}' encountered during deserialization of type '{1}'.";
        internal static string DuplicatePropertiesNotAllowed_NameSpan => UsingResourceKeys() ? "DuplicatePropertiesNotAllowed_NameSpan" : "Duplicate property '{0}' encountered during deserialization.";
        internal static string DuplicatePropertiesNotAllowed => UsingResourceKeys() ? "DuplicatePropertiesNotAllowed" : "Duplicate properties not allowed during deserialization.";
        internal static string PipeReaderCanceled => UsingResourceKeys() ? "PipeReaderCanceled" : "PipeReader.ReadAsync was canceled.";
        internal static string PolymorphicTypeClassifierReturnedNull => UsingResourceKeys() ? "PolymorphicTypeClassifierReturnedNull" : "The custom type classifier returned null, indicating it was unable to determine the target type for the JSON payload. Ensure the classifier handles all expected JSON shapes.";
        internal static string TypeClassifierMustDeriveFromJsonTypeClassifierFactory => UsingResourceKeys() ? "TypeClassifierMustDeriveFromJsonTypeClassifierFactory" : "The type classifier '{0}' specified for type '{1}' must derive from JsonTypeClassifierFactory.";
        internal static string TypeClassifierNotSupported => UsingResourceKeys() ? "TypeClassifierNotSupported" : "The type classifier '{0}' does not support type '{1}'.";
        internal static string UnionAmbiguousJsonValueType => UsingResourceKeys() ? "UnionAmbiguousJsonValueType" : "JSON value type '{0}' is ambiguous for union type '{1}' because multiple case types can use this value type. Specify a custom type classifier to support deserialization.";
        internal static string UnionCannotCreateValue => UsingResourceKeys() ? "UnionCannotCreateValue" : "Cannot create values for union type '{0}'. Ensure the type has a public single-parameter constructor for each union case, or configure a constructor in its JSON contract.";
        internal static string UnionCannotReadValue => UsingResourceKeys() ? "UnionCannotReadValue" : "Cannot read values from union type '{0}'. Ensure the type has a public object Value property, or configure a deconstructor in its JSON contract.";
        internal static string UnionCasesNotPopulated => UsingResourceKeys() ? "UnionCasesNotPopulated" : "The union type '{0}' must specify at least one union case.";
        internal static string UnionDoesNotAcceptNull => UsingResourceKeys() ? "UnionDoesNotAcceptNull" : "The union type '{0}' does not support null values.";
        internal static string UnionJsonTokenTypeNotSupported => UsingResourceKeys() ? "UnionJsonTokenTypeNotSupported" : "JSON token type '{0}' is not supported for union type '{1}'.";
        internal static string UnionRuntimeTypeNotMatchedToCase => UsingResourceKeys() ? "UnionRuntimeTypeNotMatchedToCase" : "The runtime type '{0}' is not supported by union type '{1}'.";
        internal static string UnionTypeClassifierReturnedNull => UsingResourceKeys() ? "UnionTypeClassifierReturnedNull" : "The custom type classifier for union type '{0}' returned null for JSON token type '{1}'.";
        internal static string UnionTypeStructuralClassifierAmbiguousCases => UsingResourceKeys() ? "UnionTypeStructuralClassifierAmbiguousCases" : "The JsonUnionTypeStructuralClassifier cannot classify union type '{0}' because the case types '{1}' and '{2}' can both deserialize JSON values of type '{3}'. At most one case without object property metadata per JSON value type is supported.";
        internal static string UnionTypeStructuralClassifierCaseNotSupported => UsingResourceKeys() ? "UnionTypeStructuralClassifierCaseNotSupported" : "The JsonUnionTypeStructuralClassifier cannot classify union type '{0}' because the case type '{1}' uses polymorphism or is itself a union type. Union cases that use polymorphism or are union types are not supported.";
        internal static string UnionTypeStructuralClassifierOnlyForUnions => UsingResourceKeys() ? "UnionTypeStructuralClassifierOnlyForUnions" : "The JsonUnionTypeStructuralClassifier only supports union types. The type '{0}' is being configured as a polymorphic type or another non-union classification.";
        internal static string UnionTypeStructuralClassifierPreserveReferencesNotSupported => UsingResourceKeys() ? "UnionTypeStructuralClassifierPreserveReferencesNotSupported" : "The JsonUnionTypeStructuralClassifier cannot classify union type '{0}' when reference preservation is enabled. Reference-preserving deserialization is not supported.";
        internal static string UnionTypeStructuralClassifierUnreachableObjectCase => UsingResourceKeys() ? "UnionTypeStructuralClassifierUnreachableObjectCase" : "The JsonUnionTypeStructuralClassifier cannot classify union type '{0}' because the case type '{1}' can never be selected uniquely. The case type '{2}' recognizes every property name recognized by '{1}' and has no stricter required-property or unmapped-member constraints.";
    }
}
