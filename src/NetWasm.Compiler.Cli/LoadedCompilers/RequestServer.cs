// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class RequestServer(IRequestReader requests, IMessageWriter writer, IClientRightsChecker rights, IServedCompileRunner compiles,
    IProjectFilesGuardFactory guards, IEditDropper edits) : IRequestServer
{
    // A client says what it wants at once, and takes the answer as it comes.
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(5);
    // An edit that analyzers still look at is kept or dropped once they are done. A build keeps its edit at once.
    private static readonly TimeSpan Verdict = TimeSpan.FromMinutes(2);

    private readonly IRequestReader _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly IMessageWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IClientRightsChecker _rights = rights ?? throw new ArgumentNullException(nameof(rights));
    private readonly IServedCompileRunner _compiles = compiles ?? throw new ArgumentNullException(nameof(compiles));
    private readonly IProjectFilesGuardFactory _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IEditDropper _edits = edits ?? throw new ArgumentNullException(nameof(edits));

    public bool Serve(Stream client, LoadedCompilerStart start, LoadedCompilerVersions versions)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(versions);
        if (_requests.Read(client, Silence) is not { } request) return true;
        // A client that is gone has nothing compiled for it.
        if (!Answer(client, new(LoadedCompilerAnswerKind.Accepted))) return true;
        if (WhyItEnds(client, request, versions) is { IsEmpty: false } reasons)
        {
            Answer(client, new(LoadedCompilerAnswerKind.Ending) { Lines = reasons });
            return false;
        }
        if (_compiles.Run(start.Arguments, request, _guards.Create(start)) is not { } lines)
        {
            Answer(client, new(LoadedCompilerAnswerKind.NotServed));
            return true;
        }
        // Without a word the page may not have it, and the next patch has to start from what the page has.
        if (!Answer(client, new(LoadedCompilerAnswerKind.Compiled) { Lines = lines }) || _requests.Read(client, Verdict)?.Kind != LoadedCompilerRequestKind.Keep)
            _edits.Drop();
        return true;
    }

    // Empty for a request that it may serve.
    private ImmutableArray<string> WhyItEnds(Stream client, LoadedCompilerRequest request, LoadedCompilerVersions versions)
    {
        if (request.Protocol != LoadedCompilerRequest.CurrentProtocol) return ["another protocol"];
        if (request.Kind != LoadedCompilerRequestKind.Compile) return ["asked to"];
        return
        [
            .. _rights.Check(client) ? [] : new[] { "other rights" },
            .. request.Versions?.Compiler == versions.Compiler ? [] : new[] { "another compiler or project folder" },
            .. request.Versions?.CommandLine == versions.CommandLine ? [] : new[] { "another command line" },
            .. request.Versions?.Environment == versions.Environment ? [] : new[] { "another environment" },
        ];
    }

    private bool Answer(Stream client, LoadedCompilerAnswer answer) =>
        _writer.Write(client, JsonSerializer.SerializeToUtf8Bytes(answer, LoadedCompilerJsonContext.Default.LoadedCompilerAnswer), Silence);
}
