// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class RecursionExceptionResolverTests
{
    private static readonly EntityKey Type = new(Assembly, 0x02000009);
    private static readonly EntityKey Message = new(Assembly, 0x06000009);
    private static readonly EntityKey Empty = new(Assembly, 0x0600000a);
    private static readonly EntityKey Other = new(Assembly, 0x0600000b);

    [Fact]
    public void ResolvesTheConstructorThatTakesAMessage()
    {
        var program = new Program(Message, Empty, Other);
        var resolver = new RecursionExceptionResolver(program, program, program, program);

        Assert.Equal(Message.MetadataToken, resolver.Resolve().Definition.Key.MetadataToken);
        Assert.Equal("System.TypeLoadException", program.Asked);
    }

    [Fact]
    public void ACoreLibraryWithoutItIsRejected()
    {
        var program = new Program(Empty, Other);

        Assert.Throws<CompilerException>(() => new RecursionExceptionResolver(program, program, program, program).Resolve());
    }

    [Theory]
    [InlineData("typeFinder")]
    [InlineData("methods")]
    [InlineData("methodInstances")]
    [InlineData("symbols")]
    public void CollaboratorsAreRequired(string missing)
    {
        var program = new Program();

        Assert.Equal(missing, Assert.Throws<ArgumentNullException>(() => new RecursionExceptionResolver(
            missing == "typeFinder" ? null! : program,
            missing == "methods" ? null! : program,
            missing == "methodInstances" ? null! : program,
            missing == "symbols" ? null! : program)).ParamName);
    }

    private sealed class Program(params EntityKey[] methods) :
        ITypeFinder, IMethodRepository, IMethodInstanceResolver, ISymbolFormatter
    {
        public string? Asked { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked = fullName;
            return new(Type, "System", "TypeLoadException", false, [], [.. methods]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, Type, key == Other ? "Other" : ".ctor", false,
            key == Empty ? Signature : MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference), 0);

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken,
            string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null) =>
            Instance(Definition(metadataToken, methodDisplayName), Fault);

        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
