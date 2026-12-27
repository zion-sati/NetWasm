// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// Reads a text as the C# compiler reads it. A file that is not UTF-8 or UTF-16 is read there in a code page of the machine,
/// which this process leaves to a build.
/// </summary>
internal sealed class SourceTextReader : ISourceTextReader
{
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public SourceText Read(string path, CommandLineArguments arguments)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(arguments);
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            return SourceText.From(file, arguments.Encoding ?? Strict, arguments.ChecksumAlgorithm, throwIfBinaryDetected: true, canBeEmbedded: true);
        }
        catch (Exception exception) when (exception is DecoderFallbackException or InvalidDataException)
        {
            throw new BuildNeededException($"{path} is not a text in UTF-8 or UTF-16.");
        }
    }
}
