// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Resources
{
    internal static class SR
    {
        internal static string Arg_ResMgrNotResSet => global::System.SR.UsingResourceKeys() ? "Arg_ResMgrNotResSet" : "Type parameter must refer to a subclass of ResourceSet.";
        internal static string Arg_ResourceFileUnsupportedVersion => global::System.SR.UsingResourceKeys() ? "Arg_ResourceFileUnsupportedVersion" : "The ResourceReader class does not know how to read this version of .resources files. Expected version: {0}  This file: {1}";
        internal static string Arg_ResourceNameNotExist => global::System.SR.UsingResourceKeys() ? "Arg_ResourceNameNotExist" : "The specified resource name \"{0}\" does not exist in the resource file.";
        internal static string Argument_InvalidResourceCultureName => global::System.SR.UsingResourceKeys() ? "Argument_InvalidResourceCultureName" : "The given culture name '{0}' cannot be used to locate a resource file. Resource filenames must consist of only letters, numbers, hyphens or underscores.";
        internal static string Argument_StreamNotReadable => global::System.SR.UsingResourceKeys() ? "Argument_StreamNotReadable" : "Stream was not readable.";
        internal static string Argument_StreamNotWritable => global::System.SR.UsingResourceKeys() ? "Argument_StreamNotWritable" : "Stream was not writable.";
        internal static string BadImageFormat_InvalidType => global::System.SR.UsingResourceKeys() ? "BadImageFormat_InvalidType" : "Corrupt .resources file.  The specified type doesn't exist.";
        internal static string BadImageFormat_NegativeStringLength => global::System.SR.UsingResourceKeys() ? "BadImageFormat_NegativeStringLength" : "Corrupt .resources file. String length must be non-negative.";
        internal static string BadImageFormat_ResourceDataLengthInvalid => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourceDataLengthInvalid" : "Corrupt .resources file.  The specified data length '{0}' is not a valid position in the stream.";
        internal static string BadImageFormat_ResourceNameCorrupted => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourceNameCorrupted" : "Corrupt .resources file. A resource name extends past the end of the stream.";
        internal static string BadImageFormat_ResourceNameCorrupted_NameIndex => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourceNameCorrupted_NameIndex" : "Corrupt .resources file. The resource name for name index {0} extends past the end of the stream.";
        internal static string BadImageFormat_ResourcesDataInvalidOffset => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourcesDataInvalidOffset" : "Corrupt .resources file. Invalid offset '{0}' into data section.";
        internal static string BadImageFormat_ResourcesHeaderCorrupted => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourcesHeaderCorrupted" : "Corrupt .resources file. Unable to read resources from this file because of invalid header information. Try regenerating the .resources file.";
        internal static string BadImageFormat_ResourcesIndexTooLong => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourcesIndexTooLong" : "Corrupt .resources file. String for name index '{0}' extends past the end of the file.";
        internal static string BadImageFormat_ResourcesNameInvalidOffset => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourcesNameInvalidOffset" : "Corrupt .resources file. Invalid offset '{0}' into name section.";
        internal static string BadImageFormat_ResourcesNameTooLong => global::System.SR.UsingResourceKeys() ? "BadImageFormat_ResourcesNameTooLong" : "Corrupt .resources file. Resource name extends past the end of the file.";
        internal static string BadImageFormat_TypeMismatch => global::System.SR.UsingResourceKeys() ? "BadImageFormat_TypeMismatch" : "Corrupt .resources file.  The specified type doesn't match the available data in the stream.";
        internal static string BinaryFormatter_SerializationDisallowed => global::System.SR.UsingResourceKeys() ? "BinaryFormatter_SerializationDisallowed" : "BinaryFormatter serialization and deserialization are disabled within this application. See https://aka.ms/binaryformatter for more information.";
        internal static string InvalidOperation_EnumEnded => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumEnded" : "Enumeration already finished.";
        internal static string InvalidOperation_EnumNotStarted => global::System.SR.UsingResourceKeys() ? "InvalidOperation_EnumNotStarted" : "Enumeration has not started. Call MoveNext.";
        internal static string InvalidOperation_ResourceNotStream_Name => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ResourceNotStream_Name" : "Resource '{0}' was not a Stream - call GetObject instead.";
        internal static string InvalidOperation_ResourceNotString_Name => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ResourceNotString_Name" : "Resource '{0}' was not a String - call GetObject instead.";
        internal static string InvalidOperation_ResourceNotString_Type => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ResourceNotString_Type" : "Resource was of type '{0}' instead of String - call GetObject instead.";
        internal static string NotSupported_ResourceObjectSerialization => global::System.SR.UsingResourceKeys() ? "NotSupported_ResourceObjectSerialization" : "Cannot read resources that depend on serialization.";
        internal static string NotSupported_UnseekableStream => global::System.SR.UsingResourceKeys() ? "NotSupported_UnseekableStream" : "Stream does not support seeking.";
        internal static string NotSupported_WrongResourceReader_Type => global::System.SR.UsingResourceKeys() ? "NotSupported_WrongResourceReader_Type" : "This .resources file should not be read with this reader. The resource reader type is \"{0}\".";
        internal static string ObjectDisposed_ResourceSet => global::System.SR.UsingResourceKeys() ? "ObjectDisposed_ResourceSet" : "Cannot access a closed resource set.";
        internal static string ResourceManager_ReflectionNotAllowed => global::System.SR.UsingResourceKeys() ? "ResourceManager_ReflectionNotAllowed" : "Use of ResourceManager for custom types is disabled. Set the MSBuild Property CustomResourceTypesSupport to true in order to enable it.";
        internal static string ResourceReaderIsClosed => global::System.SR.UsingResourceKeys() ? "ResourceReaderIsClosed" : "ResourceReader is closed.";
        internal static string Resources_StreamNotValid => global::System.SR.UsingResourceKeys() ? "Resources_StreamNotValid" : "Stream is not a valid resource file.";
        internal static string Argument_MustBeRuntimeAssembly => global::System.SR.UsingResourceKeys() ? "Argument_MustBeRuntimeAssembly" : "Assembly must be a runtime Assembly object.";
        internal static string InvalidOperation_ResMgrBadResSet_Type => global::System.SR.UsingResourceKeys() ? "InvalidOperation_ResMgrBadResSet_Type" : "'{0}': ResourceSet derived classes must provide a constructor that takes a String file name and a constructor that takes a Stream.";
        internal static string MissingManifestResource_MultipleBlobs => global::System.SR.UsingResourceKeys() ? "MissingManifestResource_MultipleBlobs" : "A case-insensitive lookup for resource file \"{0}\" in assembly \"{1}\" found multiple entries. Remove the duplicates or specify the exact case.";
        internal static string MissingManifestResource_NoNeutralAsm => global::System.SR.UsingResourceKeys() ? "MissingManifestResource_NoNeutralAsm" : "Could not find the resource \"{0}\" among the resources {2} embedded in the assembly \"{1}\", nor among the resources in any satellite assemblies for the specified culture. Perhaps the resources were embedded with an incorrect name.";
        internal static string MissingSatelliteAssembly_Culture_Name => global::System.SR.UsingResourceKeys() ? "MissingSatelliteAssembly_Culture_Name" : "The satellite assembly named \"{1}\" for fallback culture \"{0}\" either could not be found or could not be loaded. This is generally a setup problem. Please consider reinstalling or repairing the application.";
        internal static string NotSupported_ObsoleteResourcesFile => global::System.SR.UsingResourceKeys() ? "NotSupported_ObsoleteResourcesFile" : "Found an obsolete .resources file in assembly '{0}'. Rebuild that .resources file then rebuild that assembly.";
        internal static string Arg_InvalidNeutralResourcesLanguage_FallbackLoc => global::System.SR.UsingResourceKeys() ? "Arg_InvalidNeutralResourcesLanguage_FallbackLoc" : "The NeutralResourcesLanguageAttribute specifies an invalid or unrecognized ultimate resource fallback location: \"{0}\".";

        // NetWasm strings for its resource boundaries.
        internal static string PlatformNotSupported_ResourceManagerType => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ResourceManagerType" : "NetWasm's types have no names at run time, so ResourceManager(Type) can name the resources only for a type the program names as typeof(T); use ResourceManager(string, Assembly).";
        internal static string PlatformNotSupported_ResourceAttributes => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ResourceAttributes" : "NetWasm reads no attributes at run time, so it cannot read an assembly's SatelliteContractVersionAttribute.";
        internal static string PlatformNotSupported_ResourceManagerFiles => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ResourceManagerFiles" : "NetWasm does not create file-based resource managers; supply resource sets by overriding InternalGetResourceSet.";
        internal static string PlatformNotSupported_ResourceFiles => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ResourceFiles" : "NetWasm reads and writes .resources data through a caller-supplied stream, not a file name.";
        internal static string PlatformNotSupported_ResourceDeserialization => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ResourceDeserialization" : "NetWasm cannot deserialize custom resource types: BinaryFormatter is not available on this platform.";

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
    }
}
