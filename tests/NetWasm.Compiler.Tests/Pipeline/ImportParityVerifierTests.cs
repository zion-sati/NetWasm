// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Pipeline;

// Each import only one level reaches is named with how that level reached it: its recorded path, a step without an
// instance named by its source, or none recorded.
public sealed class ImportParityVerifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Parity");

    [Fact]
    public void NamesEachImportOnlyOneLevelReachesWithItsPath()
    {
        var mine = Import(1, "Mine");
        var theirs = Import(2, "Theirs");
        var empty = ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed());
        var program = empty with
        {
            JSImportMethods = [mine],
            ImportDependencyPaths = ImmutableDictionary<EntityKey, ImmutableStack<CompilerDependencyStep>>.Empty.Add(mine.Key,
                ImmutableStack.Create(new CompilerDependencyStep(new CompilerDiagnosticContext(new EntityKey(Assembly, 0x06000009)),
                    CompilerDependencyKind.MethodDependency))),
        };
        var reference = empty with { JSImportMethods = [theirs] };

        var error = Assert.Throws<InvalidOperationException>(() => new ImportParityVerifier().Verify(program, reference, new Symbols()));

        Assert.Contains("Mine: only this level reaches, reached through", error.Message, StringComparison.Ordinal);
        Assert.Contains("0x06000009", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Theirs: only the reference level reaches, reached through (no path recorded)", error.Message, StringComparison.Ordinal);
    }

    private static MethodDefinitionModel Import(int token, string name) =>
        new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.Void), 1)
        {
            JSImport = new InteropImportDeclaration(name, "host"),
        };

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
