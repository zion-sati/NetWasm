// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.IO.Strategies;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.FileSystem;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.IO
{
    // Opens files for the async methods of a JavaScript app that serves its own files: the open waits on the event loop, as
    // the app may need its other work to answer. Every other program opens as .NET does, which blocks until a file is open.
    public static partial class File
    {
        // An open that has started. Opened ends with the file's handle, or with what the host reported.
        private sealed class HandleOpening
        {
            private readonly FileOpening _opening;

            private HandleOpening(FileOpening opening, CancellationToken cancellationToken)
            {
                _opening = opening;
                Opened = PlatformServices.FileSystem.AsyncOpener.OpenAsync(opening, cancellationToken);
            }

            internal Task Opened { get; }

            internal SafeFileHandle Handle => _opening.Handle!;

            // What the file had when it was opened: for an append, which starts there, and where Start was asked for it.
            internal long Length => _opening.Length;

            // Invalid arguments throw from here.
            internal static HandleOpening Start(string path, FileMode mode, FileAccess access, FileShare share,
                FileOptions options, long preallocationSize, CancellationToken cancellationToken, bool needsLength = false)
            {
                FileStreamHelpers.ValidateArguments(path, mode, access, share, bufferSize: 0, options, preallocationSize);

                return new HandleOpening(
                    new FileOpening(Path.GetFullPath(path), mode, access, share, options, preallocationSize,
                        needsLength || mode == FileMode.Append),
                    cancellationToken);
            }

            // To read text, as AsyncStreamReader.
            internal static HandleOpening StartReading(string path, CancellationToken cancellationToken) =>
                Start(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.Asynchronous | FileOptions.SequentialScan,
                    preallocationSize: 0, cancellationToken);

            internal StreamReader CreateReader(Encoding encoding) =>
                new(new FileStream(Handle, FileAccess.Read, DefaultBufferSize), encoding, detectEncodingFromByteOrderMarks: true);

            internal StreamWriter CreateWriter(Encoding encoding, bool append)
            {
                var stream = new FileStream(Handle, FileAccess.Write, DefaultBufferSize);
                if (append)
                {
                    stream.Position = Length;
                }

                return new StreamWriter(stream, encoding);
            }
        }

        // The methods below pick who opens the file. The host's opens have methods of their own, as a wait in an async method
        // takes room in the program even where it cannot be reached.
        private static Task<string> InternalReadAllTextAsync(string path, Encoding encoding, CancellationToken cancellationToken)
        {
            return PlatformWorld.HostFilesCanComeLater()
                ? FromHost(path, encoding, cancellationToken)
                : InternalReadAllTextAsync(path, encoding, opened: null, cancellationToken);

            static async Task<string> FromHost(string path, Encoding encoding, CancellationToken cancellationToken)
            {
                HandleOpening opening = HandleOpening.StartReading(path, cancellationToken);
                await opening.Opened.ConfigureAwait(false);
                return await InternalReadAllTextAsync(path, encoding, opening, cancellationToken).ConfigureAwait(false);
            }
        }

        private static Task<string[]> InternalReadAllLinesAsync(string path, Encoding encoding, CancellationToken cancellationToken)
        {
            return PlatformWorld.HostFilesCanComeLater()
                ? FromHost(path, encoding, cancellationToken)
                : InternalReadAllLinesAsync(path, encoding, opened: null, cancellationToken);

            static async Task<string[]> FromHost(string path, Encoding encoding, CancellationToken cancellationToken)
            {
                HandleOpening opening = HandleOpening.StartReading(path, cancellationToken);
                await opening.Opened.ConfigureAwait(false);
                return await InternalReadAllLinesAsync(path, encoding, opening, cancellationToken).ConfigureAwait(false);
            }
        }

        private static Task WriteToFileAsync(string path, FileMode mode, ReadOnlyMemory<char> contents, Encoding encoding, CancellationToken cancellationToken)
        {
            return PlatformWorld.HostFilesCanComeLater()
                ? ToHost(path, mode, contents, encoding, cancellationToken)
                : WriteToFileAsync(path, mode, contents, encoding, opened: null, cancellationToken);

            static async Task ToHost(string path, FileMode mode, ReadOnlyMemory<char> contents, Encoding encoding, CancellationToken cancellationToken)
            {
                HandleOpening opening = HandleOpening.Start(path, mode, FileAccess.Write, FileShare.Read, FileOptions.Asynchronous,
                    GetPreallocationSize(mode, contents.Span, encoding, encoding.GetPreamble().Length), cancellationToken);
                await opening.Opened.ConfigureAwait(false);
                await WriteToFileAsync(path, mode, contents, encoding, opening, cancellationToken).ConfigureAwait(false);
            }
        }

        // WriteAllBytesAsync and AppendAllBytesAsync where the host may open the file later.
        private static async Task WriteAllBytesToHostAsync(string path, FileMode mode, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            HandleOpening opening = HandleOpening.Start(path, mode, FileAccess.Write, FileShare.Read, FileOptions.Asynchronous, preallocationSize: 0, cancellationToken);
            await opening.Opened.ConfigureAwait(false);
            using SafeFileHandle handle = opening.Handle;
            await RandomAccess.WriteAtOffsetAsync(handle, bytes, mode == FileMode.Append ? opening.Length : 0, cancellationToken).ConfigureAwait(false);
        }

        // WriteAllLinesAsync where the host may open the file later. After a failure the rest of the buffer is written with a
        // wait too: a write that cannot wait would throw and hide the failure.
        private static async Task WriteAllLinesToHostAsync(string path, Encoding encoding, bool append, IEnumerable<string> contents, CancellationToken cancellationToken)
        {
            HandleOpening opening = HandleOpening.Start(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, FileOptions.Asynchronous, preallocationSize: 0, cancellationToken);
            await opening.Opened.ConfigureAwait(false);
            StreamWriter writer = opening.CreateWriter(encoding, append);
            await using (writer.ConfigureAwait(false))
            {
                foreach (string line in contents)
                {
                    await writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
                }

                await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        // ReadAllBytesAsync where the host may open the file later. A failed open throws from the call, as in .NET, if the host
        // answered at once, and else from the task.
        private static Task<byte[]> ReadAllBytesFromHostAsync(string path, FileOptions options, CancellationToken cancellationToken)
        {
            HandleOpening opening = HandleOpening.Start(
                path, FileMode.Open, FileAccess.Read, FileShare.Read, options, preallocationSize: 0,
                cancellationToken, needsLength: true);
            if (!opening.Opened.IsCompleted)
            {
                return Core(opening, cancellationToken);
            }

            opening.Opened.GetAwaiter().GetResult();
            return ReadAllBytesAsync(opening, cancellationToken);

            static async Task<byte[]> Core(HandleOpening opening, CancellationToken cancellationToken)
            {
                await opening.Opened.ConfigureAwait(false);
                return await ReadAllBytesAsync(opening, cancellationToken).ConfigureAwait(false);
            }
        }

        private static Task<byte[]> ReadAllBytesAsync(HandleOpening opening, CancellationToken cancellationToken)
        {
            SafeFileHandle handle = opening.Handle;
            long length = opening.Length;
            if (length > Array.MaxLength)
            {
                handle.Dispose();
                return Task.FromException<byte[]>(ExceptionDispatchInfo.SetCurrentStackTrace(new IOException(SR.IO_FileTooLong2GB)));
            }

            return length > 0
                ? InternalReadAllBytesAsync(handle, (int)length, cancellationToken)
                : InternalReadAllBytesUnknownLengthAsync(handle, cancellationToken);
        }

        // ReadLinesAsync where the host may open the file later. A failed open throws from the call, as in .NET, if the host
        // answered at once, and else from the first item.
        private static IAsyncEnumerable<string> ReadLinesFromHostAsync(string path, Encoding encoding, CancellationToken cancellationToken)
        {
            HandleOpening opening = HandleOpening.StartReading(path, cancellationToken);
            if (opening.Opened.IsCompleted)
            {
                opening.Opened.GetAwaiter().GetResult();
            }

            return Core(opening, path, encoding, cancellationToken);

            static async IAsyncEnumerable<string> Core(HandleOpening opening, string path, Encoding encoding,
                CancellationToken ctEnumerable, [EnumeratorCancellation] CancellationToken ctEnumerator = default)
            {
                // As IterateFileLinesAsync, whose own opening of the file blocks.
                using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ctEnumerable, ctEnumerator);

                // Other enumerations may wait for the same open, so this one's token ends the wait only.
                await opening.Opened.WaitAsync(cts.Token).ConfigureAwait(false);
                if (opening.Handle.IsClosed)
                {
                    // Every enumeration after the first opens the file again.
                    opening = HandleOpening.StartReading(path, cts.Token);
                    await opening.Opened.WaitAsync(cts.Token).ConfigureAwait(false);
                }

                using StreamReader reader = opening.CreateReader(encoding);
                while (await reader.ReadLineAsync(cts.Token).ConfigureAwait(false) is { } line)
                {
                    yield return line;
                }
            }
        }
    }
}
