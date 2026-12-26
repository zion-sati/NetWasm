// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddedFields;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.AddedFields;

public sealed class AddedFieldAccessorResolverTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly string[] Names = ["Load", "Store", "Reference"];

    [Theory]
    [InlineData(CilOperation.LoadField, "Load")]
    [InlineData(CilOperation.StoreField, "Store")]
    [InlineData(CilOperation.LoadFieldAddress, "Reference")]
    public void EachFieldInstructionHasItsAccessorOfTheFieldsType(CilOperation operation, string accessor)
    {
        var program = new Program();
        var type = CliTypeIdentity.FromStackKind(CliValueKind.I8);

        Assert.Equal(accessor, new AddedFieldAccessorResolver(program, program, program, program).Resolve(operation, type)!.Definition.Name);
        Assert.Equal(("System.Runtime.CompilerServices.AddedFields", type), (program.Holder, program.Argument));
    }

    [Fact]
    public void NoOtherInstructionHasOne()
    {
        var program = new Program();

        Assert.Null(new AddedFieldAccessorResolver(program, program, program, program).Resolve(CilOperation.LoadFieldToken, CliTypeIdentity.FromStackKind(CliValueKind.I8)));
        Assert.Null(program.Holder);
    }

    [Fact]
    public void RequiresItsArgumentsAndCollaborators()
    {
        var program = new Program();
        Assert.Throws<ArgumentNullException>("types", () => new AddedFieldAccessorResolver(null!, program, program, program));
        Assert.Throws<ArgumentNullException>("methods", () => new AddedFieldAccessorResolver(program, null!, program, program));
        Assert.Throws<ArgumentNullException>("instances", () => new AddedFieldAccessorResolver(program, program, null!, program));
        Assert.Throws<ArgumentNullException>("symbols", () => new AddedFieldAccessorResolver(program, program, program, null!));
        Assert.Throws<ArgumentNullException>("type", () => new AddedFieldAccessorResolver(program, program, program, program).Resolve(CilOperation.LoadField, null!));
    }

    private sealed class Program : ITypeFinder, IMethodRepository, IMethodInstanceResolver, ISymbolFormatter
    {
        private static readonly EntityKey Type = new(CoreLib, 0x02000002);

        public string? Holder { get; private set; }

        public CliTypeIdentity? Argument { get; private set; }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Holder = fullName;
            return new(Type, "System.Runtime.CompilerServices", "AddedFields", false, [], [.. Names.Select((_, index) => new EntityKey(CoreLib, 0x06000001 + index))]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, Type, Names[key.MetadataToken - 0x06000001], true, MethodSignatureModel.Create(CliValueKind.Void), 0);

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset,
            CliGenericContext? genericContext = null)
        {
            Argument = Assert.Single(genericContext!.Value.MethodArguments);
            var method = GetMethod(new(source, metadataToken));
            return new(method, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), [Argument], method.Signature);
        }

        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
