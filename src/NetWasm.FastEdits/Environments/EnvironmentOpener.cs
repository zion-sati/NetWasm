// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Environments;

/// <summary>
/// Gives the nwc of the edits the variables that the nwc of the build had. The values come from this process, which dotnet watch
/// started as it did the build.
/// </summary>
internal sealed class EnvironmentOpener(ISessionOpener sessions) : ISessionOpener
{
    private readonly ISessionOpener _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));

    public SessionState Open(SessionNote note, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(note);
        var (names, salt, digest) = note.Variables;
        if (names.FirstOrDefault(static name => Environment.GetEnvironmentVariable(name) is null) is { } missing)
            throw new NoFastEditsException($"The build has a variable {missing}, and the process for the edits has none.");
        var values = names.ToImmutableDictionary(static name => name, static name => Environment.GetEnvironmentVariable(name)!);
        if (EnvironmentNote.DigestOf(salt, names.SelectMany(name => new[] { name, values[name] })) != digest)
            throw new NoFastEditsException($"The process for the edits has another value than the build in one of these variables: {string.Join(", ", names)}.");
        return _sessions.Open(note with { Build = note.Build with { Nwc = note.Build.Nwc with { Environment = values } } }, cancellationToken);
    }
}
