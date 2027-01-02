// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedValueMembersResolverTests
{
    [Fact]
    public void TheStructIsAnInstanceOfTheOneForAsManyValues()
    {
        var library = new Library();

        var members = new ReturnedValueMembersResolver(library, library, library).Resolve([Number, CliTypeIdentity.UnmanagedPointer(Number)]);

        // A pointer is no type argument.
        CliTypeIdentity[] held = [Number, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)];
        Assert.Equal(["System.Runtime.CompilerServices.ReturnedValues`2"], library.Asked);
        Assert.Equal(held, members.Type.TypeArguments);
        Assert.Equal((".ctor", members.Type), (members.Constructor.Definition.Name, members.Constructor.DeclaringType));
        Assert.Equal(held, members.Constructor.Signature.ParameterSignatureTypes);
        Assert.Equal(["Item1", "Item2"], members.Items.Select(static item => item.Definition.Name));
        Assert.Equal(held, members.Items.Select(static item => item.FieldType));
        Assert.All(members.Items, item => Assert.Equal(members.Type, item.DeclaringType));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var library = new Library();
        Assert.Throws<ArgumentNullException>(() => new ReturnedValueMembersResolver(null!, library, library));
        Assert.Throws<ArgumentNullException>(() => new ReturnedValueMembersResolver(library, null!, library));
        Assert.Throws<ArgumentNullException>(() => new ReturnedValueMembersResolver(library, library, null!));
    }

    // The fields are declared last first: they are found by name.
    private sealed class Library : ITypeFinder, IMethodRepository, IFieldRepository
    {
        private static readonly EntityKey Struct = new(Assembly, 0x02000005);
        private static readonly MethodDefinitionModel Constructor = new(new(Assembly, 0x06000001), Struct, ".ctor", false,
            new MethodSignatureModel(ReturnedArgumentsKit.Void, [CliTypeIdentity.GenericParameter(false, 0), CliTypeIdentity.GenericParameter(false, 1)]), 1);
        private static readonly FieldDefinitionModel[] Fields = [Item(2), Item(1)];

        public List<string> Asked { get; } = [];

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked.Add(fullName);
            return new(Struct, "System.Runtime.CompilerServices", "ReturnedValues`2", true, [.. Fields.Select(static field => field.Key)], [Constructor.Key]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => Constructor;

        public FieldDefinitionModel GetField(EntityKey key) => Fields.Single(field => field.Key == key);

        private static FieldDefinitionModel Item(int number) =>
            new(new(Assembly, 0x04000000 + number), Struct, $"Item{number}", CliValueKind.ValueType, false)
            {
                SignatureType = CliTypeIdentity.GenericParameter(false, number - 1),
            };
    }
}
