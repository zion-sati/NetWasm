// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.Formats.Tar uses, from its Strings.resx at dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce,
// and NetWasm's one string for a hard link it cannot create.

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

        internal static string ExtHeaderInvalidRecords => UsingResourceKeys() ? "ExtHeaderInvalidRecords" : "The extended header contains invalid records.";
        internal static string IO_AlreadyExists_Name => UsingResourceKeys() ? "IO_AlreadyExists_Name" : "Cannot create '{0}' because a file or directory with the same name already exists.";
        internal static string IO_DeviceFiles_NotSupported => UsingResourceKeys() ? "IO_DeviceFiles_NotSupported" : "Creating block or character device files is not supported on the current platform.";
        internal static string IO_FifoFiles_NotSupported => UsingResourceKeys() ? "IO_FifoFiles_NotSupported" : "Creating fifo files is not supported on the current platform.";
        internal static string IO_FileNotFound_FileName => UsingResourceKeys() ? "IO_FileNotFound_FileName" : "Could not find file '{0}'.";
        internal static string IO_NotSupported_UnreadableStream => UsingResourceKeys() ? "IO_NotSupported_UnreadableStream" : "The stream does not support reading.";
        internal static string IO_NotSupported_UnseekableStream => UsingResourceKeys() ? "IO_NotSupported_UnseekableStream" : "The stream does not support seeking.";
        internal static string IO_NotSupported_UnwritableStream => UsingResourceKeys() ? "IO_NotSupported_UnwritableStream" : "The stream does not support writing.";
        internal static string IO_PathNotFound_Path => UsingResourceKeys() ? "IO_PathNotFound_Path" : "Could not find a part of the path '{0}'.";
        internal static string IO_SeekBeforeBegin => UsingResourceKeys() ? "IO_SeekBeforeBegin" : "An attempt was made to move the position before the beginning of the stream.";
        internal static string TarCannotConvertPaxGlobalExtendedAttributesEntry => UsingResourceKeys() ? "TarCannotConvertPaxGlobalExtendedAttributesEntry" : "Cannot convert a PaxGlobalExtendedAttributesEntry into another format.";
        internal static string TarCompressionArchiveDetected => UsingResourceKeys() ? "TarCompressionArchiveDetected" : "The file appears to be a {0} archive. TAR format expected.";
        internal static string TarDuplicateExtendedAttribute => UsingResourceKeys() ? "TarDuplicateExtendedAttribute" : "The entry '{0}' has a duplicate extended attribute.";
        internal static string TarEntryBlockOrCharacterExpected => UsingResourceKeys() ? "TarEntryBlockOrCharacterExpected" : "Cannot set the 'DeviceMajor' or 'DeviceMinor' fields on an entry that does not represent a block or character device.";
        internal static string TarEntryDoesNotSupportDataStream => UsingResourceKeys() ? "TarEntryDoesNotSupportDataStream" : "The entry '{0}' has a '{1}' type, which does not support setting a data stream.";
        internal static string TarEntryFieldExceedsMaxLength => UsingResourceKeys() ? "TarEntryFieldExceedsMaxLength" : "The field '{0}' exceeds the maximum allowed length for this format.";
        internal static string TarEntryHardLinkOrSymLinkExpected => UsingResourceKeys() ? "TarEntryHardLinkOrSymLinkExpected" : "Cannot set the LinkName field on an entry that does not represent a hard link or a symbolic link.";
        internal static string TarEntryHardLinkOrSymlinkLinkNameEmpty => UsingResourceKeys() ? "TarEntryHardLinkOrSymlinkLinkNameEmpty" : "The entry is a symbolic link or a hard link but the LinkName field is null or empty.";
        internal static string TarEntryTypeNotSupported => UsingResourceKeys() ? "TarEntryTypeNotSupported" : "Entry type '{0}' not supported.";
        internal static string TarEntryTypeNotSupportedForExtracting => UsingResourceKeys() ? "TarEntryTypeNotSupportedForExtracting" : "Entry type '{0}' not supported for extraction.";
        internal static string TarEntryTypeNotSupportedInFormat => UsingResourceKeys() ? "TarEntryTypeNotSupportedInFormat" : "Entry type '{0}' not supported in format '{1}'.";
        internal static string TarExtAttrDisallowedKeyChar => UsingResourceKeys() ? "TarExtAttrDisallowedKeyChar" : "The extended attribute key '{0}' contains a disallowed '{1}' character.";
        internal static string TarExtAttrDisallowedValueChar => UsingResourceKeys() ? "TarExtAttrDisallowedValueChar" : "The value of the extended attribute key '{0}' contains a disallowed '{1}' character.";
        internal static string TarExtractingResultsFileOutside => UsingResourceKeys() ? "TarExtractingResultsFileOutside" : "Extracting the Tar entry '{0}' would have resulted in a file outside the specified destination directory: '{1}'";
        internal static string TarExtractingResultsLinkOutside => UsingResourceKeys() ? "TarExtractingResultsLinkOutside" : "Extracting the Tar entry '{0}' would have resulted in a link target outside the specified destination directory: '{1}'";
        internal static string TarFieldTooLargeForEntryFormat => UsingResourceKeys() ? "TarFieldTooLargeForEntryFormat" : "The value of the field for the current entry of format '{0}' is greater than the format allows.";
        internal static string TarGnuFormatExpected => UsingResourceKeys() ? "TarGnuFormatExpected" : "Entry '{0}' was expected to be in the GNU format, but did not have the expected version data.";
        internal static string TarInvalidChecksum => UsingResourceKeys() ? "TarInvalidChecksum" : "Checksum validation failed. The archive might be corrupted.";
        internal static string TarInvalidFormat => UsingResourceKeys() ? "TarInvalidFormat" : "The archive format is invalid: '{0}'";
        internal static string TarInvalidNumber => UsingResourceKeys() ? "TarInvalidNumber" : "The TAR archive is corrupted or invalid.";
        internal static string TarPosixFormatExpected => UsingResourceKeys() ? "TarPosixFormatExpected" : "A POSIX format was expected (Ustar or PAX), but could not be reliably determined for entry '{0}'.";
        internal static string TarSizeFieldExceedsStreamLength => UsingResourceKeys() ? "TarSizeFieldExceedsStreamLength" : "The size field of the current entry is larger than the number of bytes remaining in the archive stream.";
        internal static string TarSizeFieldNegative => UsingResourceKeys() ? "TarSizeFieldNegative" : "The size field is negative in a tar entry.";
        internal static string TarSizeFieldTooLargeForEntryType => UsingResourceKeys() ? "TarSizeFieldTooLargeForEntryType" : "The value of the size field for the current entry of type '{0}' is greater than the expected length.";
        internal static string TarStreamSeekabilityUnsupportedCombination => UsingResourceKeys() ? "TarStreamSeekabilityUnsupportedCombination" : "Cannot write the unseekable data stream of entry '{0}' into an unseekable archive stream.";
        internal static string TarUnexpectedMetadataEntry => UsingResourceKeys() ? "TarUnexpectedMetadataEntry" : "A metadata entry of type '{0}' was unexpectedly found after a metadata entry of type '{1}'.";

        // NetWasm: WASI hosts give NetWasm no way to create a hard link.
        internal static string NetWasm_HardLinks_NotSupported => UsingResourceKeys() ? "NetWasm_HardLinks_NotSupported" : "Hard links cannot be created on this platform. Extract with TarExtractOptions.HardLinkMode set to TarHardLinkMode.CopyContents to write the linked file's contents instead.";
    }
}
