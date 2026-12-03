// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.IO.Compression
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

        internal static string CDCorrupt => UsingResourceKeys() ? "CDCorrupt" :
            "Central Directory corrupt.";
        internal static string CannotBeReadInCreateMode => UsingResourceKeys() ? "CannotBeReadInCreateMode" :
            "Cannot open entry for reading when archive is opened in create mode.";
        internal static string CannotBeWrittenInReadMode => UsingResourceKeys() ? "CannotBeWrittenInReadMode" :
            "Cannot open entry for writing when archive is opened in read-only mode.";
        internal static string CentralDirectoryInvalid => UsingResourceKeys() ? "CentralDirectoryInvalid" :
            "Central Directory is invalid.";
        internal static string CrcMismatch => UsingResourceKeys() ? "CrcMismatch" :
            "The CRC32 checksum of the extracted data does not match the expected value from the archive.";
        internal static string CreateInReadMode => UsingResourceKeys() ? "CreateInReadMode" :
            "Cannot create entries on an archive opened in read mode.";
        internal static string CreateModeCapabilities => UsingResourceKeys() ? "CreateModeCapabilities" :
            "Cannot use create mode on a non-writable stream.";
        internal static string CreateModeCreateEntryWhileOpen => UsingResourceKeys() ? "CreateModeCreateEntryWhileOpen" :
            "Entries cannot be created while previously created entries are still open.";
        internal static string CreateModeWriteOnceAndOneEntryAtATime => UsingResourceKeys() ? "CreateModeWriteOnceAndOneEntryAtATime" :
            "Entries in create mode may only be written to once, and only one entry may be held open at a time.";
        internal static string DateTimeOutOfRange => UsingResourceKeys() ? "DateTimeOutOfRange" :
            "The DateTimeOffset specified cannot be converted into a Zip file timestamp.";
        internal static string DeleteOnlyInUpdate => UsingResourceKeys() ? "DeleteOnlyInUpdate" :
            "Delete can only be used when the archive is in Update mode.";
        internal static string DeleteOpenEntry => UsingResourceKeys() ? "DeleteOpenEntry" :
            "Cannot delete an entry currently open for writing.";
        internal static string DeletedEntry => UsingResourceKeys() ? "DeletedEntry" :
            "Cannot modify deleted entry.";
        internal static string EOCDNotFound => UsingResourceKeys() ? "EOCDNotFound" :
            "End of Central Directory record could not be found.";
        internal static string EmptyPassword => UsingResourceKeys() ? "EmptyPassword" :
            "A non-empty password is required for creating an encrypted entry.";
        internal static string EncryptionNotSpecified => UsingResourceKeys() ? "EncryptionNotSpecified" :
            "Encryption type is not specified.";
        internal static string EntriesInCreateMode => UsingResourceKeys() ? "EntriesInCreateMode" :
            "Cannot access entries in Create mode.";
        internal static string EntryNameAndCommentEncodingNotSupported => UsingResourceKeys() ? "EntryNameAndCommentEncodingNotSupported" :
            "The specified encoding is not supported for entry names and comments.";
        internal static string EntryNamesTooLong => UsingResourceKeys() ? "EntryNamesTooLong" :
            "Entry names cannot require more than 2^16 bits.";
        internal static string EntryTooLarge => UsingResourceKeys() ? "EntryTooLarge" :
            "Entries larger than 4GB are not supported in Update mode.";
        internal static string EntryUncompressedSizeTooLargeForUpdateMode => UsingResourceKeys() ? "EntryUncompressedSizeTooLargeForUpdateMode" :
            "Entries with uncompressed data larger than 2GB are not supported in Update mode.";
        internal static string FieldTooBigCompressedSize => UsingResourceKeys() ? "FieldTooBigCompressedSize" :
            "Compressed Size cannot be held in an Int64.";
        internal static string FieldTooBigLocalHeaderOffset => UsingResourceKeys() ? "FieldTooBigLocalHeaderOffset" :
            "Local Header Offset cannot be held in an Int64.";
        internal static string FieldTooBigNumEntries => UsingResourceKeys() ? "FieldTooBigNumEntries" :
            "Number of Entries cannot be held in an Int64.";
        internal static string FieldTooBigOffsetToCD => UsingResourceKeys() ? "FieldTooBigOffsetToCD" :
            "Offset to Central Directory cannot be held in an Int64.";
        internal static string FieldTooBigOffsetToZip64EOCD => UsingResourceKeys() ? "FieldTooBigOffsetToZip64EOCD" :
            "Offset to Zip64 End Of Central Directory record cannot be held in an Int64.";
        internal static string FieldTooBigUncompressedSize => UsingResourceKeys() ? "FieldTooBigUncompressedSize" :
            "Uncompressed Size cannot be held in an Int64.";
        internal static string FrozenAfterWrite => UsingResourceKeys() ? "FrozenAfterWrite" :
            "Cannot modify entry in Create mode after entry has been opened for writing.";
        internal static string HiddenStreamName => UsingResourceKeys() ? "HiddenStreamName" :
            "A stream from ZipArchiveEntry has been disposed.";
        internal static string InvalidAesStrength => UsingResourceKeys() ? "InvalidAesStrength" :
            "Invalid AES strength value.";
        internal static string InvalidFileAccess => UsingResourceKeys() ? "InvalidFileAccess" :
            "The specified FileAccess value is not valid.";
        internal static string InvalidOffsetToZip64EOCD => UsingResourceKeys() ? "InvalidOffsetToZip64EOCD" :
            "Invalid offset to the Zip64 End of Central Directory record.";
        internal static string InvalidPassword => UsingResourceKeys() ? "InvalidPassword" :
            "The password did not match.";
        internal static string LengthAfterWrite => UsingResourceKeys() ? "LengthAfterWrite" :
            "Length properties are unavailable once an entry has been opened for writing.";
        internal static string LocalFileHeaderCorrupt => UsingResourceKeys() ? "LocalFileHeaderCorrupt" :
            "A local file header is corrupt.";
        internal static string NotSupported => UsingResourceKeys() ? "NotSupported" :
            "This operation is not supported.";
        internal static string NumEntriesWrong => UsingResourceKeys() ? "NumEntriesWrong" :
            "Number of entries expected in End Of Central Directory does not correspond to number of entries in Central Directory.";
        internal static string PasswordRequired => UsingResourceKeys() ? "PasswordRequired" :
            "A password is required for encrypted entries.";
        internal static string PlatformNotSupported_Compression => UsingResourceKeys() ? "PlatformNotSupported_Compression" :
            "System.IO.Compression is not supported on this platform.";
        internal static string ReadModeCapabilities => UsingResourceKeys() ? "ReadModeCapabilities" :
            "Cannot use read mode on a non-readable stream.";
        internal static string ReadOnlyArchive => UsingResourceKeys() ? "ReadOnlyArchive" :
            "Cannot modify read-only archive.";
        internal static string ReadingNotSupported => UsingResourceKeys() ? "ReadingNotSupported" :
            "This stream from ZipArchiveEntry does not support reading.";
        internal static string SeekingNotSupported => UsingResourceKeys() ? "SeekingNotSupported" :
            "This stream from ZipArchiveEntry does not support seeking.";
        internal static string SetLengthRequiresSeekingAndWriting => UsingResourceKeys() ? "SetLengthRequiresSeekingAndWriting" :
            "SetLength requires a stream that supports seeking and writing.";
        internal static string SplitSpanned => UsingResourceKeys() ? "SplitSpanned" :
            "Split or spanned archives are not supported.";
        internal static string TruncatedZipCryptoHeader => UsingResourceKeys() ? "TruncatedZipCryptoHeader" :
            "The encryption header is truncated.";
        internal static string UnexpectedStreamLength => UsingResourceKeys() ? "UnexpectedStreamLength" :
            "The decompressed data length does not match the expected value from the archive.";
        internal static string UnsupportedCompression => UsingResourceKeys() ? "UnsupportedCompression" :
            "The archive entry was compressed using an unsupported compression method.";
        internal static string UnsupportedEncryptionMethod => UsingResourceKeys() ? "UnsupportedEncryptionMethod" :
            "The entry's encryption method is not supported.";
        internal static string UpdateModeCapabilities => UsingResourceKeys() ? "UpdateModeCapabilities" :
            "Update mode requires a stream with read, write, and seek capabilities.";
        internal static string UpdateModeOneStream => UsingResourceKeys() ? "UpdateModeOneStream" :
            "Entries cannot be opened multiple times in Update mode.";
        internal static string WinZipEncryptionNotSupportedOnPlatform => UsingResourceKeys() ? "WinZipEncryptionNotSupportedOnPlatform" :
            "WinZip AES encryption is not supported on this platform.";
        internal static string WritingNotSupported => UsingResourceKeys() ? "WritingNotSupported" :
            "This stream from ZipArchiveEntry does not support writing.";
        internal static string Zip64EOCDNotWhereExpected => UsingResourceKeys() ? "Zip64EOCDNotWhereExpected" :
            "Zip 64 End of Central Directory Record not where indicated.";
        internal static string ZLibErrorDLLLoadError => UsingResourceKeys() ? "ZLibErrorDLLLoadError" : "The underlying compression routine could not be loaded correctly.";
        internal static string ZLibErrorIncorrectInitParameters => UsingResourceKeys() ? "ZLibErrorIncorrectInitParameters" : "The underlying compression routine received incorrect initialization parameters.";
        internal static string ZLibErrorNotEnoughMemory => UsingResourceKeys() ? "ZLibErrorNotEnoughMemory" : "The underlying compression routine could not reserve sufficient memory.";
        internal static string ZLibErrorUnexpected => UsingResourceKeys() ? "ZLibErrorUnexpected" : "The underlying compression routine returned an unexpected error code: '{0}'.";
        internal static string ZLibErrorVersionMismatch => UsingResourceKeys() ? "ZLibErrorVersionMismatch" : "The version of the underlying compression routine does not match expected version.";
        internal static string CannotWriteToDeflateStream => UsingResourceKeys() ? "CannotWriteToDeflateStream" : "Writing to the compression stream is not supported.";
        internal static string GenericInvalidData => UsingResourceKeys() ? "GenericInvalidData" : "Found invalid data while decoding.";
        internal static string InvalidBeginCall => UsingResourceKeys() ? "InvalidBeginCall" : "Only one asynchronous reader or writer is allowed time at one time.";
        internal static string NotSupported_UnreadableStream => UsingResourceKeys() ? "NotSupported_UnreadableStream" : "Stream does not support reading.";
        internal static string InvalidHuffmanData => UsingResourceKeys() ? "InvalidHuffmanData" : "Failed to construct a huffman tree using the length array. The stream might be corrupted.";
        internal static string InvalidBlockLength => UsingResourceKeys() ? "InvalidBlockLength" : "Block length does not match with its complement.";
        internal static string UnknownBlockType => UsingResourceKeys() ? "UnknownBlockType" : "Unknown block type. Stream might be corrupted.";
        internal static string UnknownState => UsingResourceKeys() ? "UnknownState" : "Decoder is in some unknown state. This might be caused by corrupted data.";
        internal static string ArgumentOutOfRange_Enum => UsingResourceKeys() ? "ArgumentOutOfRange_Enum" : "Enum value was out of legal range.";
        internal static string CannotReadFromDeflateStream => UsingResourceKeys() ? "CannotReadFromDeflateStream" : "Reading from the compression stream is not supported.";
        internal static string NotSupported_UnwritableStream => UsingResourceKeys() ? "NotSupported_UnwritableStream" : "Stream does not support writing.";
        internal static string TruncatedData => UsingResourceKeys() ? "TruncatedData" : "Found truncated data while decoding.";
        internal static string ZLibErrorInconsistentStream => UsingResourceKeys() ? "ZLibErrorInconsistentStream" : "The stream state of the underlying compression routine is inconsistent.";
        internal static string PlatformNotSupported_ZstandardCompression => UsingResourceKeys() ? "PlatformNotSupported_ZstandardCompression" : "Zstandard compression is not supported on this platform.";
    }
}
