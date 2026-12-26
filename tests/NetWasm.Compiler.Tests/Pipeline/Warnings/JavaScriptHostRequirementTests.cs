// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

// Where no JavaScript host runs the program, each reached method that needs one warns NW1023 once, in name order,
// whether the program reaches it as a definition, as a constructed instance or both; the as-error switch fails naming
// every one. With a JavaScript host, or nothing to tell of, nothing happens.
public sealed class JavaScriptHostRequirementTests
{
    private static readonly AssemblyIdentity Assembly = new("Interop");

    [Fact]
    public void EachReachedMethodWarnsOnceInNameOrder()
    {
        var warnings = Finder().Find(Program(), new Symbols(), Preparation(javaScriptHost: false)).ToArray();

        Assert.Equal(["Lib.Global", "Lib.Log"], warnings.Select(static warning => warning.Method));
        Assert.All(warnings, static warning =>
        {
            Assert.Equal("NW1023", warning.Id);
            Assert.StartsWith($"{warning.Method} needs a JavaScript host, which this program does not have; calling it throws " +
                "PlatformNotSupportedException. Build with NetWasmRawWasm=true", warning.Text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TheAsErrorSwitchFailsNamingEveryMethod()
    {
        var error = Assert.Throws<CompilerException>(() =>
            Validator().Validate(Program(), new Symbols(), Preparation(javaScriptHost: false, asError: true)));

        Assert.Equal(DiagnosticCode.JavaScriptInteropWithoutHost, error.Diagnostic.Code);
        Assert.Equal("Lib.Global", error.Diagnostic.Method);
        Assert.Contains("Lib.Global, Lib.Log. Build with NetWasmRawWasm=true", error.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void ACompileWithAHostWithoutTheSwitchOrWithNothingToTellOfGoesOn(bool javaScriptHost, bool asError, bool required) =>
        Validator().Validate(Program(required), new Symbols(), Preparation(javaScriptHost, asError));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AProgramWithAHostOrWithNothingToTellOfHasNoWarning(bool javaScriptHost, bool required) =>
        Assert.Empty(Finder().Find(Program(required), new Symbols(), Preparation(javaScriptHost)));

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("program", () => Validator().Validate(null!, new Symbols(), Preparation(false)));
        Assert.Throws<ArgumentNullException>("symbols", () => Validator().Validate(Program(), null!, Preparation(false)));
        Assert.Throws<ArgumentNullException>("preparation", () => Validator().Validate(Program(), new Symbols(), null!));
        Assert.Throws<ArgumentNullException>("program", () => new JavaScriptHostMethodFinder().Find(null!, new Symbols()));
        Assert.Throws<ArgumentNullException>("symbols", () => new JavaScriptHostMethodFinder().Find(Program(), null!));
        Assert.Throws<ArgumentNullException>("methods", () => new JavaScriptHostRequirementFinder(null!));
        Assert.Throws<ArgumentNullException>("methods", () => new JavaScriptHostRequirementValidator(null!));
    }

    private static JavaScriptHostRequirementFinder Finder() => new(new JavaScriptHostMethodFinder());

    private static JavaScriptHostRequirementValidator Validator() => new(new JavaScriptHostMethodFinder());

    private static CompilationPreparation Preparation(bool javaScriptHost, bool asError = false)
    {
        var preparation = EditedMethodFixtures.Preparation();
        return new(preparation.ComponentContract, preparation.Entry, preparation.Exports, preparation.ReachabilityRoots,
            preparation.EntryPointArgumentFactory, preparation.EntryPointExit, preparation.OptimizationSettings,
            preparation.World with { JavaScriptHost = javaScriptHost })
        {
            JavaScriptInteropAsError = asError,
        };
    }

    // Log and Global need a JavaScript host (when required); Plain does not. Global is also a constructed instance.
    private static ReachableProgram Program(bool required = true)
    {
        ManagedMethodBody Body(int token, string name, bool needsHost) => ValidationTestData.ManagedMethodBody(
            [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())],
            new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name, true,
                MethodSignatureModel.Create(CliValueKind.Void), 1)
            { RequiresJavaScriptHost = needsHost && required });

        var log = Body(0x06000001, "Log", needsHost: true);
        var plain = Body(0x06000002, "Plain", needsHost: false);
        var global = Body(0x06000003, "Global", needsHost: true);
        return new ReachableProgram(null,
            ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty
                .Add(log.Method.Definition.Key, log)
                .Add(plain.Method.Definition.Key, plain)
                .Add(global.Method.Definition.Key, global).ToProgramDictionary(),
            [], [], [], [], [], [], [], [], [])
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.WithComparers(StringComparer.Ordinal)
                .Add(global.Method.CanonicalName, global).ToProgramDictionary(),
        };
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => $"Lib.{method.Name}";
    }
}
