// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class RegexCallReplacementReader(
    IConstantRegexCallReader calls,
    IRegexDeclarationValidator declarations,
    IGeneratedRegexMethodReader methods,
    IGeneratedRegexMethodNamer names) : IRegexCallReplacementReader
{
    private readonly IConstantRegexCallReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IRegexDeclarationValidator _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    private readonly IGeneratedRegexMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IGeneratedRegexMethodNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public ImmutableArray<CallReplacement> Read(IEnumerable<string> assemblyPaths, string generatedAssemblyPath)
    {
        ArgumentNullException.ThrowIfNull(assemblyPaths);
        var generated = _methods.Read(generatedAssemblyPath);
        // For a pattern the generator writes no code for, it writes `new Regex` of the same constants: the call that is there
        // already does that, and is smaller.
        var declined = _calls.Read(generatedAssemblyPath).Select(call => call.Declaration).ToHashSet();
        return [.. assemblyPaths.SelectMany(path => _calls.Read(path))
            .Where(call => _declarations.Accepts(call.Declaration) && !declined.Contains(call.Declaration))
            .Select(call => new CallReplacement(call.Caller, call.IlOffset, generated[_names.Name(call.Member, call.Declaration)]))];
    }
}
