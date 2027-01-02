// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Runtime.ExceptionServices;

namespace NetWasm.Compiler.Tests.Correctness;

internal sealed class DifferentialCorpusRunner(
    ICorpusRunDirectoryFactory directories,
    IRoslynCorpusCompiler compiler,
    ICompiledCorpusRunner compiled,
    ICorpusMatrixExpander matrices,
    ICorpusRunDirectoryCleaner cleanup) : IDifferentialCorpusRunner
{
    public void Run(CorpusFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        var profiles = fixture.Matrix is { } selection
            ? matrices.Expand(CorpusInputKind.CSharp, selection).Select(cell => cell.Profile).Distinct().ToImmutableArray()
            : CilProfiles.Roslyn;
        var root = directories.Create();
        try
        {
            var mismatches = new List<Exception>();
            foreach (var profile in profiles)
            {
                var directory = Path.Combine(root, profile.ToString());
                var compilation = compiler.Compile(fixture, profile, directory);
                try
                {
                    compiled.Run(compilation);
                }
                catch (Exception mismatch) when (fixture.ReportAllMismatches && HoldsOnlyMismatches(mismatch))
                {
                    // The other profile's CIL is another program: its results say whether it is wrong as well.
                    mismatches.Add(mismatch);
                }
            }
            if (mismatches.Count == 1)
            {
                ExceptionDispatchInfo.Throw(mismatches[0]);
            }
            if (mismatches.Count > 1)
            {
                throw new AggregateException(mismatches).Flatten();
            }
            cleanup.Clean(root);
        }
        catch (Exception failure)
        {
            failure.Data["CorpusRunDirectory"] = root;
            throw;
        }
    }

    private static bool HoldsOnlyMismatches(Exception failure) => failure is CorpusOracleMismatchException ||
        failure is AggregateException all && all.InnerExceptions.All(item => item is CorpusOracleMismatchException);
}
