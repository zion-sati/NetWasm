// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

internal interface ICorpusApplicationCompiler
{
    CorpusCompilerResponse Compile(
        CorpusCompilation compilation,
        CorpusCompilerRequest compilerRequest,
        CancellationToken cancellationToken = default);
}

internal sealed class CorpusApplicationCompiler(
    CompilerCorrectnessEnvironment environment,
    ICorpusCompilerRequestWriter requests,
    IQualifiedProcessRunner processes,
    IOracleOperationProgressReporter progress,
    ICorpusCompilerProcessVerifier verifier,
    ICorpusCompilerResponseReader responses) : ICorpusApplicationCompiler
{
    public CorpusCompilerResponse Compile(
        CorpusCompilation compilation,
        CorpusCompilerRequest compilerRequest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        ArgumentNullException.ThrowIfNull(compilerRequest);
        cancellationToken.ThrowIfCancellationRequested();
        var requestPath = compilerRequest.ModulePath + ".request.json";
        var responsePath = compilerRequest.ModulePath + ".response.json";
        requests.Write(requestPath, compilerRequest);
        // Each compile the host makes for the request gets the per-process limit.
        var request = new QualifiedProcessRequest(
            environment.DotNetPath,
            [environment.CompilerHostPath, requestPath, responsePath],
            environment.ProcessTimeout * environment.CompilerHostCompiles)
        {
            Progress = (completed, total) => progress.ReportCompilerPhases(
                compilation.Fixture.Name, compilerRequest.Target, completed, total),
        };
        var process = processes.Run(request, cancellationToken);
        var invocation = new CorpusCompilerInvocation(
            compilation, compilerRequest.Target, request, requestPath, responsePath,
            compilerRequest.ModulePath, compilerRequest.DiagnosticTracePath,
            compilerRequest.ReferencePaths, compilerRequest.SourcePaths);
        verifier.Verify(invocation, process);
        return responses.Read(invocation, process);
    }
}
