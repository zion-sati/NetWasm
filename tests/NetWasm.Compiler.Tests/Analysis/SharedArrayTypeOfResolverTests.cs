// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// CoreLib's System.SharedArrays defines exactly one static TypeOf; any other shape is a runtime contract the compiler
// cannot build shared arrays' GetType on.
public sealed class SharedArrayTypeOfResolverTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");

    [Theory]
    [InlineData("an instance TypeOf only")]
    [InlineData("two static TypeOfs")]
    public void ATypeOfOtherThanOneStaticMethodIsAContractError(string shape)
    {
        MethodDefinitionModel Method(int token, bool isStatic) => new(new(CoreLib, 0x06000000 + token), new(CoreLib, 0x02000001),
            "TypeOf", isStatic, MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference), 1);
        MethodDefinitionModel[] methods = shape == "two static TypeOfs" ? [Method(1, true), Method(2, true)] : [Method(1, false)];
        var program = new Program(methods);
        var resolver = AsResolver(new SharedArrayTypeOfResolver(program, program, Unused<IMethodInstanceResolver>(), Unused<ISymbolFormatter>()));

        var error = Assert.Throws<CompilerException>(resolver.Resolve);

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
    }

    private static ISharedArrayTypeOfResolver AsResolver(ISharedArrayTypeOfResolver resolver) => resolver;

    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnexpectedCall>();

    public class UnexpectedCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"a failing resolve called {targetMethod?.Name}");
    }

    private sealed class Program(MethodDefinitionModel[] methods) : ITypeFinder, IMethodRepository
    {
        public TypeDefinitionModel FindType(string fullName, string feature) => new(new(CoreLib, 0x02000001), "System", "SharedArrays", false, [],
            [.. methods.Select(method => method.Key)]);

        public MethodDefinitionModel GetMethod(EntityKey key) => methods.Single(method => method.Key == key);
    }
}
