// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// The strings System.IO.Compression.Brotli uses, from CoreLib's SR classes (dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce)
// or System.IO.Compression.Brotli's Strings.resx at that commit.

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

        internal static string ArgumentOutOfRange_Enum => UsingResourceKeys() ? "ArgumentOutOfRange_Enum" : "Enum value was out of legal range.";
        internal static string InvalidBeginCall => UsingResourceKeys() ? "InvalidBeginCall" : "Only one asynchronous reader or writer is allowed time at one time.";
        internal static string Stream_FalseCanRead => UsingResourceKeys() ? "Stream_FalseCanRead" : "Stream does not support reading.";
        internal static string Stream_FalseCanWrite => UsingResourceKeys() ? "Stream_FalseCanWrite" : "Stream does not support writing.";
        internal static string BrotliDecoder_Create => UsingResourceKeys() ? "BrotliDecoder_Create" : "Failed to create BrotliDecoder instance";
        internal static string BrotliDecoder_Disposed => UsingResourceKeys() ? "BrotliDecoder_Disposed" : "Can not access a closed Decoder.";
        internal static string BrotliStream_Compress_UnsupportedOperation => UsingResourceKeys() ? "BrotliStream_Compress_UnsupportedOperation" : "Can not perform Read operations on a BrotliStream constructed with CompressionMode.Compress.";
        internal static string BrotliStream_Decompress_InvalidData => UsingResourceKeys() ? "BrotliStream_Decompress_InvalidData" : "Decoder ran into invalid data.";
        internal static string BrotliStream_Decompress_InvalidStream => UsingResourceKeys() ? "BrotliStream_Decompress_InvalidStream" : "BrotliStream.BaseStream returned more bytes than requested in Read.";
        internal static string BrotliStream_Decompress_TruncatedData => UsingResourceKeys() ? "BrotliStream_Decompress_TruncatedData" : "Found truncated data while decoding.";
        internal static string BrotliEncoder_Create => UsingResourceKeys() ? "BrotliEncoder_Create" : "Failed to create BrotliEncoder instance";
        internal static string BrotliEncoder_Disposed => UsingResourceKeys() ? "BrotliEncoder_Disposed" : "Can not access a closed Encoder.";
        internal static string BrotliEncoder_InvalidSetParameter => UsingResourceKeys() ? "BrotliEncoder_InvalidSetParameter" : "The BrotliEncoder {0} can not be changed at current encoder state.";
        internal static string BrotliEncoder_Quality => UsingResourceKeys() ? "BrotliEncoder_Quality" : "Provided BrotliEncoder Quality of {0} is not between the minimum value of {1} and the maximum value of {2}";
        internal static string BrotliEncoder_Window => UsingResourceKeys() ? "BrotliEncoder_Window" : "Provided BrotliEncoder Window of {0} is not between the minimum value of {1} and the maximum value of {2}";
        internal static string BrotliStream_Compress_InvalidData => UsingResourceKeys() ? "BrotliStream_Compress_InvalidData" : "Encoder ran into invalid data.";
        internal static string BrotliStream_Decompress_UnsupportedOperation => UsingResourceKeys() ? "BrotliStream_Decompress_UnsupportedOperation" : "Can not perform Write operations on a BrotliStream constructed with CompressionMode.Decompress.";
    }
}
