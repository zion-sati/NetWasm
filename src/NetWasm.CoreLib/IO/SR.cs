// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.IO
{
    internal static class SR
    {
        internal static string IO_InvalidReadLength => global::System.SR.UsingResourceKeys() ? "IO_InvalidReadLength" : "The read operation returned an invalid length.";
        internal static string InvalidOperation_AsyncIOInProgress => global::System.SR.UsingResourceKeys() ? "InvalidOperation_AsyncIOInProgress" : "The stream is currently in use by a previous operation on the stream.";
        internal static string ObjectDisposed_ReaderClosed => global::System.SR.UsingResourceKeys() ? "ObjectDisposed_ReaderClosed" : "Cannot read from a closed TextReader.";
        internal static string Arg_DecBitCtor => global::System.SR.UsingResourceKeys() ? "Arg_DecBitCtor" : "Decimal constructor requires an array or span of four valid decimal bytes.";
        internal static string IO_InvalidStringLen_Len => global::System.SR.UsingResourceKeys() ? "IO_InvalidStringLen_Len" : "BinaryReader encountered an invalid string length of {0} characters.";
        internal static string Format_Bad7BitInt => global::System.SR.UsingResourceKeys() ? "Format_Bad7BitInt" : "Too many bytes in what should have been a 7-bit encoded integer.";
        internal static string Arg_SurrogatesNotAllowedAsSingleChar => global::System.SR.UsingResourceKeys() ? "Arg_SurrogatesNotAllowedAsSingleChar" : "Unicode surrogate characters must be written out as pairs together in the same call, not individually. Consider passing in a character array instead.";
        internal static string ArgumentOutOfRange_IndexCount => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_IndexCount" : "Index and count must refer to a location within the string.";
        internal static string ObjectDisposed_WriterClosed => global::System.SR.UsingResourceKeys() ? "ObjectDisposed_WriterClosed" : "Cannot write to a closed TextWriter.";
        internal static string Arg_PathEmpty => global::System.SR.UsingResourceKeys() ? "Arg_PathEmpty" : "The path is empty.";
        internal static string Arg_BasePathNotFullyQualified => global::System.SR.UsingResourceKeys() ? "Arg_BasePathNotFullyQualified" : "Basepath argument is not fully qualified.";
        internal static string ArgumentOutOfRange_MustBePositive => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_MustBePositive" : "'{0}' must be greater than zero.";
        internal static string InvalidOperation_TimeoutsNotSupported => global::System.SR.UsingResourceKeys() ? "InvalidOperation_TimeoutsNotSupported" : "Timeouts are not supported on this stream.";
        internal static string NotSupported_CannotWriteToBufferedStreamIfReadBufferCannotBeFlushed => global::System.SR.UsingResourceKeys() ? "NotSupported_CannotWriteToBufferedStreamIfReadBufferCannotBeFlushed" : "Cannot write to a BufferedStream while the read buffer is not empty if the underlying stream is not seekable. Ensure that the stream underlying this BufferedStream can seek or avoid interleaving read and write operations on this BufferedStream.";
        internal static string ArgumentOutOfRange_StreamPosition => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_StreamPosition" : "Stream position must be non-negative and less than or equal to {0}.";
        internal static string PersistedFiles_NoHomeDirectory => global::System.SR.UsingResourceKeys() ? "PersistedFiles_NoHomeDirectory" : "The home directory of the current user could not be determined.";
        internal static string NotSupported_UnwritableStream => global::System.SR.UsingResourceKeys() ? "NotSupported_UnwritableStream" : "Stream does not support writing.";
        internal static string UnauthorizedAccess_MemStreamBuffer => global::System.SR.UsingResourceKeys() ? "UnauthorizedAccess_MemStreamBuffer" : "MemoryStream's internal buffer cannot be accessed.";
        internal static string Arg_BadDecimal => global::System.SR.UsingResourceKeys() ? "Arg_BadDecimal" : "Read an invalid decimal value from the buffer.";
        internal static string Arg_BufferTooSmall => global::System.SR.UsingResourceKeys() ? "Arg_BufferTooSmall" : "Not enough space available in the buffer.";
        internal static string ArgumentOutOfRange_Enum => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_Enum" : "Enum value was out of legal range.";
        internal static string ArgumentOutOfRange_LengthGreaterThanCapacity => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_LengthGreaterThanCapacity" : "The length cannot be greater than the capacity.";
        internal static string ArgumentOutOfRange_PositionLessThanCapacityRequired => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_PositionLessThanCapacityRequired" : "The position may not be greater or equal to the capacity of the accessor.";
        internal static string ArgumentOutOfRange_UnmanagedMemStreamLength => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_UnmanagedMemStreamLength" : "UnmanagedMemoryStream length must be non-negative and less than 2^63 - 1 - baseAddress.";
        internal static string ArgumentOutOfRange_UnmanagedMemStreamWrapAround => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_UnmanagedMemStreamWrapAround" : "The UnmanagedMemoryStream capacity would wrap around the high end of the address space.";
        internal static string Argument_InvalidOffLen => global::System.SR.UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string Argument_InvalidSafeBufferOffLen => global::System.SR.UsingResourceKeys() ? "Argument_InvalidSafeBufferOffLen" : "Offset and length were greater than the size of the SafeBuffer.";
        internal static string Argument_InvalidSeekOrigin => global::System.SR.UsingResourceKeys() ? "Argument_InvalidSeekOrigin" : "Invalid seek origin.";
        internal static string Argument_NotEnoughBytesToRead => global::System.SR.UsingResourceKeys() ? "Argument_NotEnoughBytesToRead" : "There are not enough bytes remaining in the accessor to read at this position.";
        internal static string Argument_NotEnoughBytesToWrite => global::System.SR.UsingResourceKeys() ? "Argument_NotEnoughBytesToWrite" : "There are not enough bytes remaining in the accessor to write at this position.";
        internal static string Argument_OffsetAndCapacityOutOfBounds => global::System.SR.UsingResourceKeys() ? "Argument_OffsetAndCapacityOutOfBounds" : "Offset and capacity were greater than the size of the view.";
        internal static string Argument_UnmanagedMemAccessorWrapAround => global::System.SR.UsingResourceKeys() ? "Argument_UnmanagedMemAccessorWrapAround" : "The UnmanagedMemoryAccessor capacity and offset would wrap around the high end of the address space.";
        internal static string IO_FixedCapacity => global::System.SR.UsingResourceKeys() ? "IO_FixedCapacity" : "Unable to expand length of this stream beyond its capacity.";
        internal static string IO_SeekBeforeBegin => global::System.SR.UsingResourceKeys() ? "IO_SeekBeforeBegin" : "An attempt was made to move the position before the beginning of the stream.";
        internal static string IO_StreamTooLong => global::System.SR.UsingResourceKeys() ? "IO_StreamTooLong" : "Stream was too long.";
        internal static string IndexOutOfRange_UMSPosition => global::System.SR.UsingResourceKeys() ? "IndexOutOfRange_UMSPosition" : "Unmanaged memory stream position was beyond the capacity of the stream.";
        internal static string InvalidOperation_CalledTwice => global::System.SR.UsingResourceKeys() ? "InvalidOperation_CalledTwice" : "The method cannot be called twice on the same instance.";
        internal static string NotSupported_Reading => global::System.SR.UsingResourceKeys() ? "NotSupported_Reading" : "Accessor does not support reading.";
        internal static string NotSupported_UmsSafeBuffer => global::System.SR.UsingResourceKeys() ? "NotSupported_UmsSafeBuffer" : "This operation is not supported for an UnmanagedMemoryStream created from a SafeBuffer.";
        internal static string NotSupported_Writing => global::System.SR.UsingResourceKeys() ? "NotSupported_Writing" : "Accessor does not support writing.";
        internal static string ObjectDisposed_ViewAccessorClosed => global::System.SR.UsingResourceKeys() ? "ObjectDisposed_ViewAccessorClosed" : "Cannot access a closed accessor.";

        // NetWasm strings for its file-system enumeration boundaries.

        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
        internal static string Arg_FileIsDirectory_Name => global::System.SR.UsingResourceKeys() ? "Arg_FileIsDirectory_Name" : "The target file '{0}' is a directory, not a file.";
        internal static string Arg_InvalidFileAttrs => global::System.SR.UsingResourceKeys() ? "Arg_InvalidFileAttrs" : "Invalid File or Directory attributes value.";
        internal static string Arg_InvalidHandle => global::System.SR.UsingResourceKeys() ? "Arg_InvalidHandle" : "Invalid handle.";
        internal static string Arg_InvalidUnixFileMode => global::System.SR.UsingResourceKeys() ? "Arg_InvalidUnixFileMode" : "Invalid UnixFileMode value.";
        internal static string Arg_Path2IsRooted => global::System.SR.UsingResourceKeys() ? "Arg_Path2IsRooted" : "Second path fragment must not be a drive or UNC name.";
        internal static string Argument_DirectorySeparatorInvalid => global::System.SR.UsingResourceKeys() ? "Argument_DirectorySeparatorInvalid" : "The value may not contain directory separator characters.";
        internal static string Argument_InvalidAppendMode => global::System.SR.UsingResourceKeys() ? "Argument_InvalidAppendMode" : "Append access can be requested only in write-only mode.";
        internal static string Argument_InvalidFileModeAndAccessCombo => global::System.SR.UsingResourceKeys() ? "Argument_InvalidFileModeAndAccessCombo" : "Combining FileMode: {0} with FileAccess: {1} is invalid.";
        internal static string Argument_InvalidPreallocateAccess => global::System.SR.UsingResourceKeys() ? "Argument_InvalidPreallocateAccess" : "Preallocation size can be requested only in write mode.";
        internal static string Argument_InvalidPreallocateMode => global::System.SR.UsingResourceKeys() ? "Argument_InvalidPreallocateMode" : "Preallocation size can be requested only for new files.";
        internal static string Argument_InvalidSubPath => global::System.SR.UsingResourceKeys() ? "Argument_InvalidSubPath" : "The directory specified, '{0}', is not a subdirectory of '{1}'.";
        internal static string Argument_InvalidUnixCreateMode => global::System.SR.UsingResourceKeys() ? "Argument_InvalidUnixCreateMode" : "UnixCreateMode can be requested only for modes that can create new files.";
        internal static string Argument_NullCharInPath => global::System.SR.UsingResourceKeys() ? "Argument_NullCharInPath" : "Null character in path.";
        internal static string Argument_PathEmpty => global::System.SR.UsingResourceKeys() ? "Argument_PathEmpty" : "Path cannot be the empty string or all whitespace.";
        internal static string Argument_StreamNotReadable => global::System.SR.UsingResourceKeys() ? "Argument_StreamNotReadable" : "Stream was not readable.";
        internal static string Argument_StreamNotWritable => global::System.SR.UsingResourceKeys() ? "Argument_StreamNotWritable" : "Stream was not writable.";
        internal static string IO_AlreadyExists_Name => global::System.SR.UsingResourceKeys() ? "IO_AlreadyExists_Name" : "Cannot create '{0}' because a file or directory with the same name already exists.";
        internal static string IO_CannotReplaceSameFile => global::System.SR.UsingResourceKeys() ? "IO_CannotReplaceSameFile" : "The source '{0}' and destination '{1}' are the same file.";
        internal static string IO_FileNotFound_FileName => global::System.SR.UsingResourceKeys() ? "IO_FileNotFound_FileName" : "Could not find file '{0}'.";
        internal static string IO_FileTooLong2GB => global::System.SR.UsingResourceKeys() ? "IO_FileTooLong2GB" : "The file is too long. This operation is currently limited to supporting files less than 2 gigabytes in size.";
        internal static string IO_NotAFile => global::System.SR.UsingResourceKeys() ? "IO_NotAFile" : "The specified path '{0}' is not a file.";
        internal static string IO_PathNotFound_Path => global::System.SR.UsingResourceKeys() ? "IO_PathNotFound_Path" : "Could not find a part of the path '{0}'.";
        internal static string IO_SeekAppendOverwrite => global::System.SR.UsingResourceKeys() ? "IO_SeekAppendOverwrite" : "Unable seek backward to overwrite data that previously existed in a file opened in Append mode.";
        internal static string IO_SetLengthAppendTruncate => global::System.SR.UsingResourceKeys() ? "IO_SetLengthAppendTruncate" : "Unable to truncate data that previously existed in a file opened in Append mode.";
        internal static string IO_SourceDestMustBeDifferent => global::System.SR.UsingResourceKeys() ? "IO_SourceDestMustBeDifferent" : "Source and destination path must be different.";
        internal static string IO_TooManySymbolicLinkLevels => global::System.SR.UsingResourceKeys() ? "IO_TooManySymbolicLinkLevels" : "Too many levels of symbolic links in '{0}'.";
        internal static string IO_UnknownFileName => global::System.SR.UsingResourceKeys() ? "IO_UnknownFileName" : "[Unknown]";
        internal static string PlatformNotSupported_FileEncryption => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_FileEncryption" : "File encryption is not supported on this platform.";
        internal static string PlatformNotSupported_OSXFileLocking => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_OSXFileLocking" : "Locking/unlocking file regions is not supported on this platform. Use FileShare on the entire file instead.";
        internal static string PlatformNotSupported_UnixFileMode => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_UnixFileMode" : "Unix file modes are not supported on this platform.";
        internal static string UnauthorizedAccess_IODenied_Path => global::System.SR.UsingResourceKeys() ? "UnauthorizedAccess_IODenied_Path" : "Access to the path '{0}' is denied.";
        internal static string Arg_DirectoryNotFoundException => global::System.SR.UsingResourceKeys() ? "Arg_DirectoryNotFoundException" : "Unable to find the specified directory.";
        internal static string Arg_EndOfStreamException => global::System.SR.UsingResourceKeys() ? "Arg_EndOfStreamException" : "Attempted to read past the end of the stream.";
        internal static string Arg_IOException => global::System.SR.UsingResourceKeys() ? "Arg_IOException" : "I/O error occurred.";
        internal static string GenericInvalidData => global::System.SR.UsingResourceKeys() ? "GenericInvalidData" : "Found invalid data while decoding.";
        internal static string IO_DirectoryName_Name => global::System.SR.UsingResourceKeys() ? "IO_DirectoryName_Name" : "Directory path: '{0}'";
        internal static string IO_DirectoryNotFound_Path => global::System.SR.UsingResourceKeys() ? "IO_DirectoryNotFound_Path" : "Could not find directory '{0}'.";
        internal static string IO_FileLoad => global::System.SR.UsingResourceKeys() ? "IO_FileLoad" : "Could not load the specified file.";
        internal static string IO_FileLoad_FileName => global::System.SR.UsingResourceKeys() ? "IO_FileLoad_FileName" : "Could not load the file '{0}'.";
        internal static string IO_FileLoad_RequestedBy => global::System.SR.UsingResourceKeys() ? "IO_FileLoad_RequestedBy" : "Requested by: {0}";
        internal static string IO_FileName_Name => global::System.SR.UsingResourceKeys() ? "IO_FileName_Name" : "File name: '{0}'";
        internal static string IO_FileNotFound => global::System.SR.UsingResourceKeys() ? "IO_FileNotFound" : "Unable to find the specified file.";
        internal static string IO_PathTooLong => global::System.SR.UsingResourceKeys() ? "IO_PathTooLong" : "The specified file name or path is too long, or a component of the specified path is too long.";
    }
}
