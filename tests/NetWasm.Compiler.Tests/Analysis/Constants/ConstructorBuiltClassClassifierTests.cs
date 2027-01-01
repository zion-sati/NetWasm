// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class ConstructorBuiltClassClassifierTests
{
    private static readonly AssemblyIdentity Fixture = new("Classes");

    [Theory]
    [InlineData("Plain", true)]
    [InlineData("Derived", true)]
    [InlineData("List", true)]
    [InlineData("Value", false)]
    [InlineData("Face", false)]
    // Native code may fill one.
    [InlineData("Sequential", false)]
    // The runtime makes some exceptions before the program starts.
    [InlineData("Failure", false)]
    // A new array is an object of it, and no constructor runs.
    [InlineData("Array", false)]
    // A boxed enum is an object of both.
    [InlineData("Enum", false)]
    [InlineData("ValueType", false)]
    public void OnlyAPlainClassIsBuiltByItsConstructorsAlone(string name, bool expected)
    {
        var types = new Types();
        var classifier = new ConstructorBuiltClassClassifier(types, types, types);
        Assert.Equal(expected, classifier.Classify(Types.Key(name)));
        var asked = types.Asked;
        Assert.Equal(expected, classifier.Classify(Types.Key(name)));
        Assert.Equal(asked, types.Asked);
    }

    [Fact]
    public void ItsCollaboratorsAreRequired()
    {
        var types = new Types();
        Assert.Throws<ArgumentNullException>("typeIdentities", () => new ConstructorBuiltClassClassifier(null!, types, types));
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new ConstructorBuiltClassClassifier(types, null!, types));
        Assert.Throws<ArgumentNullException>("baseTypes", () => new ConstructorBuiltClassClassifier(types, types, null!));
    }

    private sealed class Types : ITypeIdentityResolver, ITypeDefinitionResolver, IBaseTypeResolver
    {
        private static readonly string[] Names = ["Object", "Plain", "Derived", "List", "Value", "Face", "Sequential", "Failure", "Exception", "Array", "Enum", "ValueType"];

        private static readonly string[] OfSystem = ["Object", "Exception", "Array", "Enum", "ValueType"];

        public int Asked { get; private set; }

        public static EntityKey Key(string name) => new(Fixture, 0x02000001 + Array.IndexOf(Names, name));

        public CliTypeIdentity GetTypeIdentity(EntityKey type)
        {
            Asked++;
            return Named(Names[type.MetadataToken - 0x02000001]);
        }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var name = Name(identity);
            return new(Key(name), Namespace(name), name, name == "Value", [], [])
            {
                IsInterface = name == "Face",
                LayoutKind = name == "Sequential" ? CliTypeLayoutKind.Sequential : CliTypeLayoutKind.Auto,
                GenericArity = name == "List" ? 1 : 0,
            };
        }

        // A generic definition's base type is only found through its instantiation.
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => Name(type) switch
        {
            "Object" => null,
            "Derived" => Named("Plain"),
            "Failure" => Named("Exception"),
            "Enum" => Named("ValueType"),
            "List" when type.Shape != CliTypeShape.GenericInstantiation => throw new InvalidOperationException("The definition is open."),
            _ => Named("Object"),
        };

        private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Fixture, Namespace(name), name, name == "Value");

        private static string Namespace(string name) => OfSystem.Contains(name) ? "System" : "Test";

        private static string Name(CliTypeIdentity type) => Names.Single(name => type == Named(name) ||
            type == CliTypeIdentity.GenericInstantiation(Named(name), [CliTypeIdentity.GenericParameter(false, 0)]));
    }
}
