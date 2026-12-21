// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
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

    // A native import the host supplies (Wasm import linkage) is a host import; one bound to a library the module links
    // (here libc, as Math's libm functions are) is not, so only the first fails when one level alone reaches it.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ANativeImportIsAHostImportOnlyWhenTheHostSuppliesIt(bool wasmImportLinkage, bool fails)
    {
        var native = new MethodDefinitionModel(new(Assembly, 0x06000003), new(Assembly, 0x02000001), "exp", true,
            MethodSignatureModel.Create(CliValueKind.F8, CliValueKind.F8), 1)
        {
            NativeImport = new NativeImportDeclaration("libc", "exp", default, false, false, null)
            {
                HasWasmImportLinkage = wasmImportLinkage,
            },
        };
        var owner = CliTypeIdentity.Named(Assembly, "Parity", "Owner", false);
        var instance = new MethodInstanceModel(native, owner, [], native.Signature);
        // A managed method beside it, which imports nothing.
        var managed = new MethodInstanceModel(Import(4, "Managed") with { JSImport = null }, owner, [],
            MethodSignatureModel.Create(CliValueKind.Void));
        var empty = ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed());
        var program = empty with
        {
            MethodInstances = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(instance.CanonicalName, instance)
                .Add(managed.CanonicalName, managed).ToProgramDictionary(),
        };

        var error = Record.Exception(() => new ImportParityVerifier().Verify(program, empty, new Symbols()));

        if (fails)
        {
            Assert.Contains("exp: only this level reaches", Assert.IsType<InvalidOperationException>(error).Message,
                StringComparison.Ordinal);
        }
        else
        {
            Assert.Null(error);
        }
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
