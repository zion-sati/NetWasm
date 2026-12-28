// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

/// <summary>Needs the C# compiler only once a build can be read, so that the server also gets an answer if none can.</summary>
internal sealed class ComposedSession(ISessionComposer composer) : ISessionOpener, IEditLoop
{
    private readonly ISessionComposer _composer = composer ?? throw new ArgumentNullException(nameof(composer));
    private (ISessionOpener Opener, IEditLoop Edits)? _session;

    public SessionState Open(SessionNote note, CancellationToken cancellationToken) => (_session ??= _composer.Compose(note)).Opener.Open(note, cancellationToken);

    public Task<Exception?> RunAsync(SessionState state, ChannelReader<FileSaved> saves) =>
        (_session ?? throw new InvalidOperationException("No session is open.")).Edits.RunAsync(state, saves);
}
