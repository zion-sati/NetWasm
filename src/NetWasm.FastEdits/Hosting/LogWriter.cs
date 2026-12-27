// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text;

namespace NetWasm.FastEdits.Hosting;

/// <summary>Writes a file that only the user can read. At its longest it starts anew, so it never fills the disk.</summary>
internal sealed class LogWriter : TextWriter
{
    public const string FileName = "fast-edit.log";

    private readonly FileStream _file;
    private readonly int _longest;

    public LogWriter(string folder, int longest = 1 << 20)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        // The one of an earlier process may be a link, or belong to another.
        var path = Path.Combine(folder, FileName);
        File.Delete(path);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.ReadWrite | FileShare.Delete, BufferSize = 0 };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        _file = new(path, options);
        _longest = longest;
    }

    public override Encoding Encoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public override void Write(char value) => Write([value]);

    public override void Write(string? value) => Write(value.AsSpan());

    public override void Write(char[] buffer, int index, int count) => Write(buffer.AsSpan(index, count));

    public override void Write(ReadOnlySpan<char> buffer)
    {
        var bytes = new byte[Encoding.GetByteCount(buffer)];
        Encoding.GetBytes(buffer, bytes);
        if (_file.Length + bytes.Length > _longest) _file.SetLength(0);
        _file.Seek(0, SeekOrigin.End);
        _file.Write(bytes.AsSpan(0, Math.Min(bytes.Length, _longest)));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _file.Dispose();
        base.Dispose(disposing);
    }
}
