// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.ComponentModel.TypeConverter uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.ComponentModel.TypeConverter's Strings.resx at that commit.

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

        internal static string ConvertInvalidPrimitive => UsingResourceKeys() ? "ConvertInvalidPrimitive" : "{0} is not a valid value for {1}.";
        internal static string InvalidColor => UsingResourceKeys() ? "InvalidColor" : "Color '{0}' is not valid.";
        internal static string ComponentResourceManagerReflectionNotSupported => UsingResourceKeys() ? "ComponentResourceManagerReflectionNotSupported" : "Applying resources to properties through reflection is not supported on NetWasm. Site the component in design mode to apply resources through its property descriptors.";
        internal static string CultureInfoConverterDefaultCultureString => UsingResourceKeys() ? "CultureInfoConverterDefaultCultureString" : "(Default)";
        internal static string CultureInfoConverterInvalidCulture => UsingResourceKeys() ? "CultureInfoConverterInvalidCulture" : "The {0} culture cannot be converted to a CultureInfo object on this computer.";
        internal static string CollectionConverterText => UsingResourceKeys() ? "CollectionConverterText" : "(Collection)";
        internal static string InvalidArgumentValue => UsingResourceKeys() ? "InvalidArgumentValue" : "Value of '{0}' cannot be empty.";
        internal static string BinaryFormatterMessage => UsingResourceKeys() ? "BinaryFormatterMessage" : "BinaryFormatter serialization is obsolete and should not be used. See https://aka.ms/binaryformatter for more information.";
        internal static string PlatformNotSupported_DefaultAttribute => UsingResourceKeys() ? "PlatformNotSupported_DefaultAttribute" : "Finding the default of an attribute type outside the framework needs reflection, which NetWasm does not have.";
        internal static string PlatformNotSupported_LicenseBinaryFormatter => UsingResourceKeys() ? "PlatformNotSupported_LicenseBinaryFormatter" : "BinaryFormatter license serialization is not available on this NetWasm platform.";
        internal static string InvalidNullArgument => UsingResourceKeys() ? "InvalidNullArgument" : "Null is not a valid value for {0}.";
        internal static string MemberRelationshipService_RelationshipNotSupported => UsingResourceKeys() ? "MemberRelationshipService_RelationshipNotSupported" : "Relationships between {0}.{1} and {2}.{3} are not supported.";
        internal static string ErrorInvalidServiceInstance => UsingResourceKeys() ? "ErrorInvalidServiceInstance" : "The service instance must derive from or implement {0}.";
        internal static string ErrorServiceExists => UsingResourceKeys() ? "ErrorServiceExists" : "The service {0} already exists in the service container.";
        internal static string LicFileProviderFileNotSupported => UsingResourceKeys() ? "LicFileProviderFileNotSupported" : "Reading license files next to the component assembly is not supported on NetWasm. Supply the license key through the license context.";
        internal static string LicMgrActivationNotSupported => UsingResourceKeys() ? "LicMgrActivationNotSupported" : "Creating a licensed component from a type chosen at run time is not supported on NetWasm.";
        internal static string LicMgrAlreadyLocked => UsingResourceKeys() ? "LicMgrAlreadyLocked" : "The CurrentContext property of the LicenseManager is already locked by another user.";
        internal static string LicMgrContextCannotBeChanged => UsingResourceKeys() ? "LicMgrContextCannotBeChanged" : "The CurrentContext property of the LicenseManager is currently locked and cannot be changed.";
        internal static string LicMgrDifferentUser => UsingResourceKeys() ? "LicMgrDifferentUser" : "The CurrentContext property of the LicenseManager can only be unlocked with the same contextUser.";
        internal static string LicMgrProviderDiscoveryNotSupported => UsingResourceKeys() ? "LicMgrProviderDiscoveryNotSupported" : "Discovering a type's LicenseProviderAttribute is not supported on NetWasm. Call the license provider directly.";
        internal static string MaskedTextProviderInvalidCharError => UsingResourceKeys() ? "MaskedTextProviderInvalidCharError" : "The specified character value is not allowed for this property.";
        internal static string MaskedTextProviderMaskInvalidChar => UsingResourceKeys() ? "MaskedTextProviderMaskInvalidChar" : "The specified mask contains invalid characters.";
        internal static string MaskedTextProviderPasswordAndPromptCharError => UsingResourceKeys() ? "MaskedTextProviderPasswordAndPromptCharError" : "The PasswordChar and PromptChar values cannot be the same.";
        internal static string NullableConverterBadCtorArg => UsingResourceKeys() ? "NullableConverterBadCtorArg" : "The specified type is not a nullable type.";
        internal static string NullableConverterInstanceDescriptorNotSupported => UsingResourceKeys() ? "NullableConverterInstanceDescriptorNotSupported" : "Converting a nullable value to an InstanceDescriptor needs constructor metadata, which is not supported on NetWasm.";
        internal static string TypeDescriptorMetadataDiscoveryNotSupported => UsingResourceKeys() ? "TypeDescriptorMetadataDiscoveryNotSupported" : "Discovering members and attributes of a type is not supported on NetWasm. Register a TypeDescriptionProvider or implement ICustomTypeDescriptor to describe the type.";
        internal static string TypeDescriptorTypeActivationNotSupported => UsingResourceKeys() ? "TypeDescriptorTypeActivationNotSupported" : "Constructing a type chosen at run time is not supported on NetWasm. Supply instances through a TypeDescriptionProvider.";
        internal static string ComObjectDescriptorsNotSupported => UsingResourceKeys() ? "ComObjectDescriptorsNotSupported" : "COM object type descriptor functionality has been disabled in the app configuration and is not supported.";
        internal static string ConvertToException => UsingResourceKeys() ? "ConvertToException" : "'{0}' is unable to convert '{1}' to '{2}'.";
        internal static string CustomTypeProviderNotImplemented => UsingResourceKeys() ? "CustomTypeProviderNotImplemented" : "Custom type providers must implement member {0}.";
        internal static string TypeDescriptorAlreadyAssociated => UsingResourceKeys() ? "TypeDescriptorAlreadyAssociated" : "The primary and secondary objects are already associated with each other.";
        internal static string TypeDescriptorArgsCountMismatch => UsingResourceKeys() ? "TypeDescriptorArgsCountMismatch" : "The number of elements in the Type and Object arrays must match.";
        internal static string TypeDescriptorExpectedElementType => UsingResourceKeys() ? "TypeDescriptorExpectedElementType" : "Expected types in the collection to be of type {0}.";
        internal static string TypeDescriptorProviderError => UsingResourceKeys() ? "TypeDescriptorProviderError" : "The type description provider {0} has returned null from {1} which is illegal.";
        internal static string TypeDescriptorReflectedDescriptorNotSupported => UsingResourceKeys() ? "TypeDescriptorReflectedDescriptorNotSupported" : "Creating reflected member descriptors and designers is not supported on NetWasm.";
        internal static string TypeDescriptorSameAssociation => UsingResourceKeys() ? "TypeDescriptorSameAssociation" : "Cannot create an association when the primary and secondary objects are the same.";
        internal static string TypeDescriptorTypeEnumerationNotSupported => UsingResourceKeys() ? "TypeDescriptorTypeEnumerationNotSupported" : "Refreshing the types of a module or assembly is not supported on NetWasm.";
        internal static string TypeIsNotRegistered => UsingResourceKeys() ? "TypeIsNotRegistered" : "The type {0} is not registered. Call 'TypeDescriptor.RegisterType()' to register the type.";
        internal static string PropertyValueInvalidEntry => UsingResourceKeys() ? "PropertyValueInvalidEntry" : "IDictionary parameter contains at least one entry that is not valid. Ensure all values are consistent with the object's properties.";
        internal static string TextParseFailedFormat => UsingResourceKeys() ? "TextParseFailedFormat" : "Text \"{0}\" cannot be parsed. The expected text format is \"{1}\".";
        internal static string ExtendedProtectionPolicyInstanceDescriptorNotSupported => UsingResourceKeys() ? "ExtendedProtectionPolicyInstanceDescriptorNotSupported" : "Converting an ExtendedProtectionPolicy to an InstanceDescriptor needs constructor metadata, which is not supported on NetWasm.";

        internal static string Array => UsingResourceKeys() ? "Array" : "{0} Array";
        internal static string Collection => UsingResourceKeys() ? "Collection" : "(Collection)";
        internal static string ConvertFromException => UsingResourceKeys() ? "ConvertFromException" : "{0} cannot convert from {1}.";
        internal static string EnumConverterInvalidValue => UsingResourceKeys() ? "EnumConverterInvalidValue" : "The value '{0}' is not a valid value for the enum '{1}'.";
        internal static string EnumInvalidValue => UsingResourceKeys() ? "EnumInvalidValue" : "Type provided must be an Enum.";
        internal static string none => UsingResourceKeys() ? "none" : "(none)";
        internal static string toStringNone => UsingResourceKeys() ? "toStringNone" : "(none)";
        internal static string Null => UsingResourceKeys() ? "Null" : "(null)";
        internal static string Text => UsingResourceKeys() ? "Text" : "(Text)";
        internal static string InstanceDescriptorCannotBeStatic => UsingResourceKeys() ? "InstanceDescriptorCannotBeStatic" : "Parameter cannot be static.";
        internal static string InstanceDescriptorMustBeStatic => UsingResourceKeys() ? "InstanceDescriptorMustBeStatic" : "Parameter must be static.";
        internal static string InstanceDescriptorMustBeReadable => UsingResourceKeys() ? "InstanceDescriptorMustBeReadable" : "Parameter must be readable.";
        internal static string InstanceDescriptorLengthMismatch => UsingResourceKeys() ? "InstanceDescriptorLengthMismatch" : "Length mismatch.";
        internal static string CantModifyListSortDescriptionCollection => UsingResourceKeys() ? "CantModifyListSortDescriptionCollection" : "Once a ListSortDescriptionCollection has been created it can't be modified.";
        internal static string LicExceptionTypeOnly => UsingResourceKeys() ? "LicExceptionTypeOnly" : "A valid license cannot be granted for the type {0}. Contact the manufacturer of the component for more information.";
        internal static string LicExceptionTypeAndInstance => UsingResourceKeys() ? "LicExceptionTypeAndInstance" : "An instance of type '{1}' was being created, and a valid license could not be granted for the type '{0}'. Please,  contact the manufacturer of the component for more information.";
        internal static string InstanceCreationEditorDefaultText => UsingResourceKeys() ? "InstanceCreationEditorDefaultText" : "(New...)";
        internal static string CHECKOUTCanceled => UsingResourceKeys() ? "CHECKOUTCanceled" : "The checkout was canceled by the user.";
    }
}
