// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Hosting.Build.Digests;

// Reads a file again only if its size or time changed since a build noted its digest. After an edit under `dotnet watch` most of
// what a build lists is as it was, and a program's module can be hundreds of megabytes.
internal sealed class RememberingFileDigestReader(IFileDigestReader digests, IFileStampReader stamps, BuildFileDigests build,
    TimeProvider clock) : IFileDigestReader
{
    // A file that was just written can change again and keep its time, as far as the file system tells times apart.
    private static readonly TimeSpan Settled = TimeSpan.FromSeconds(2);

    private readonly IFileDigestReader _digests = digests ?? throw new ArgumentNullException(nameof(digests));
    private readonly IFileStampReader _stamps = stamps ?? throw new ArgumentNullException(nameof(stamps));
    private readonly BuildFileDigests _build = build ?? throw new ArgumentNullException(nameof(build));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public string Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (_build.Noted is not { } noted) return _digests.Read(path);
        var file = Path.GetFullPath(path);
        // Taken before the file is read: a write from here on gives the file another time.
        var stamp = _stamps.Read(file);
        if ((_build.Added.TryGetValue(file, out var known) || noted.TryGetValue(file, out known)) && known.File == stamp) return known.Digest;
        var now = _clock.GetUtcNow().UtcDateTime;
        var digest = _digests.Read(file);
        if (stamp is { } read && now - read.Written >= Settled) _build.Added[file] = new(read, digest);
        return digest;
    }
}
