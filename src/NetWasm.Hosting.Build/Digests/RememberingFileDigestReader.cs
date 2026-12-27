// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;

namespace NetWasm.Hosting.Build.Digests;

// Reads a file again only if its size or time changed since a build noted its digest. After an edit under `dotnet watch` most of
// what a build lists is as it was, and a program's module can be hundreds of megabytes.
internal sealed class RememberingFileDigestReader(IFileDigestReader digests, IFileStampReader stamps, IFileDigestNotesReader notes,
    IFileDigestNotesWriter writer, TimeProvider clock) : IFileDigestReader, IFileDigestKeeper
{
    // A file that was just written can change again and keep its time, as far as the file system tells times apart.
    private static readonly TimeSpan Settled = TimeSpan.FromSeconds(2);

    private readonly IFileDigestReader _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    private readonly IFileStampReader _stamps = stamps ?? throw new ArgumentNullException(nameof(stamps));
    private readonly IFileDigestNotesReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly IFileDigestNotesWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Dictionary<string, RememberedDigest> _new = new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, RememberedDigest>? _known;

    public string Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _known ??= _notes.Read();
        if (_known is null) return _digests.Read(path);
        var file = Path.GetFullPath(path);
        // Taken before the file is read: a write from here on gives the file another time.
        var stamp = _stamps.Read(file);
        if ((_new.TryGetValue(file, out var known) || _known.TryGetValue(file, out known)) && known.File == stamp) return known.Digest;
        var now = _clock.GetUtcNow().UtcDateTime;
        var digest = _digests.Read(file);
        if (stamp is { } read && now - read.Written >= Settled) _new[file] = new(read, digest);
        return digest;
    }

    public void Keep()
    {
        if (_new.Count == 0) return;
        var files = new Dictionary<string, RememberedDigest>(_new, StringComparer.Ordinal);
        // A file that is gone would stay in the notes, and one with a new name at each build would make them grow.
        foreach (var (path, digest) in _known!)
            if (!files.ContainsKey(path) && _stamps.Read(path) is not null) files.Add(path, digest);
        _writer.Write(files);
    }
}
