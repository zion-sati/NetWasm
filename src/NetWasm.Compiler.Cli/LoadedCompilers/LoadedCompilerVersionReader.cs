// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class LoadedCompilerVersionReader(
    IReadOnlyDictionary<string, string> environment,
    ICompilerProgramDescriber programs,
    ICommandLineDescriber commandLines,
    IEnvironmentDescriber environments,
    ITextListDigester digests) : ILoadedCompilerVersionReader
{
    private readonly IReadOnlyDictionary<string, string> _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    private readonly ICompilerProgramDescriber _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly ICommandLineDescriber _commandLines = commandLines ?? throw new ArgumentNullException(nameof(commandLines));
    private readonly IEnvironmentDescriber _environments = environments ?? throw new ArgumentNullException(nameof(environments));
    private readonly ITextListDigester _digests = digests ?? throw new ArgumentNullException(nameof(digests));

    public LoadedCompilerVersions Read(CompilerProgram program, NwcArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(arguments);
        return new(_digests.Digest(_programs.Describe(program)), _digests.Digest(_commandLines.Describe(arguments)),
            _digests.Digest(_environments.Describe(_environment)));
    }
}
