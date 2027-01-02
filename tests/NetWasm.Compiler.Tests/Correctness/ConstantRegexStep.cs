// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Tasks.ConstantRegexes;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Runs the SDK's build-time regex step (NetWasmBuildTimeRegex) on a compiled corpus fixture: the classes its build tasks run,
// with .NET 11's generator between them, which NetWasm.App.Ref carries.
internal sealed class ConstantRegexStep : IDisposable
{
    private readonly TestAssets _assets = TestAssets.Create();

    public string GeneratedSource { get; private set; } = string.Empty;

    public CorpusCompilation Apply(CorpusCompilation compilation, int expectedCalls)
    {
        var assembly = compilation.NetWasm.AssemblyPath;
        var declarations = new RegexDeclarationValidator();
        var calls = ConstantRegexFactory.Calls().Read(assembly).Where(call => declarations.Accepts(call.Declaration)).ToArray();
        GeneratedSource = ConstantRegexFactory.Source().Write(calls);
        var generated = _assets.CompileSourceWithAnalyzers("NetWasm.GeneratedRegexes", GeneratedSource, [Generator()], optimize: true);
        var replacements = ConstantRegexFactory.Replacements().Read([assembly], generated);
        Assert.Equal(expectedCalls, replacements.Length);
        var list = Path.Combine(_assets.Directory, "call-replacements.txt");
        File.WriteAllText(list, new CallReplacementListWriter().Write(replacements));
        return compilation with
        {
            Fixture = compilation.Fixture with
            {
                NetWasmReferencePaths = compilation.Fixture.NetWasmReferencePaths.Add(generated),
                CallReplacementsPath = list,
            },
        };
    }

    public void Dispose() => _assets.Dispose();

    private static string Generator() => Directory
        .GetDirectories(Path.Combine(Path.GetDirectoryName(DotNetHost.Executable)!, "packs", "Microsoft.NETCore.App.Ref"), "11.0.*")
        .Where(directory => !Path.GetFileName(directory).Contains('-', StringComparison.Ordinal))
        .OrderByDescending(directory => Version.Parse(Path.GetFileName(directory)))
        .Select(directory => Path.Combine(directory, "analyzers", "dotnet", "cs", "System.Text.RegularExpressions.Generator.dll"))
        .First(File.Exists);
}
