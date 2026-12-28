// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;
using Code = (CilOperation Operation, CilOperand? Operand, int Height);

public sealed class StaticObjectReaderTests
{
    private static readonly EntityKey Lambdas = new(Assembly, 0x02000021);
    private static readonly EntityKey Own = new(Assembly, 0x04000001);
    private static readonly EntityKey Other = new(Assembly, 0x04000002);
    private static readonly MethodInstanceModel Constructor = Method(".ctor", 60, 0, isStatic: false, declaringType: Square, returns: false);
    private static readonly Code Made = Calls(CilOperation.NewObject, Constructor, 0);
    private static readonly Code Return = Row(CilOperation.Return, 0);

    [Fact]
    public void AnObjectTheStaticConstructorMakesFirstIsAlwaysSet()
    {
        var program = new Program(Made, Row(CilOperation.Nop, 1), Store(Own), Made, Store(Other), Return);
        var reader = program.Reader();

        Assert.True(reader.IsAlwaysSet(Own));
        Assert.True(reader.IsAlwaysSet(Own));
        // The other's store comes after it.
        Assert.False(reader.IsAlwaysSet(Other));
        // Each field is read once.
        Assert.Equal(2, program.Reads);
    }

    [Theory]
    [InlineData("its constructor runs other code")]
    [InlineData("a struct")]
    [InlineData("an unknown constructor")]
    [InlineData("null")]
    [InlineData("the result of a call")]
    [InlineData("set again")]
    [InlineData("its address is taken")]
    [InlineData("stored in another instantiation's field")]
    [InlineData("not stored")]
    [InlineData("empty")]
    [InlineData("the object alone")]
    [InlineData("not readonly")]
    [InlineData("not static")]
    [InlineData("no static constructor")]
    [InlineData("a static constructor that cannot be read")]
    public void AnythingElseMayBeNull(string fact)
    {
        Code[] code = fact switch
        {
            "a struct" => [Calls(CilOperation.NewObject, Constructor with { DeclaringType = Point }, 0), Store(Own), Return],
            "an unknown constructor" => [Row(CilOperation.NewObject, 0), Store(Own), Return],
            "the result of a call" => [Calls(CilOperation.Call, Constructor, 0), Store(Own), Return],
            "null" => [Row(CilOperation.LoadNull, 0), Store(Own), Return],
            "set again" => [Made, Store(Own), Row(CilOperation.LoadNull, 0), Store(Own), Return],
            "its address is taken" => [Made, Store(Own), Row(CilOperation.LoadStaticFieldAddress, 0, new CilOperand.Entity(Own)), Row(CilOperation.Pop, 1), Return],
            "stored in another instantiation's field" => [Made, Row(CilOperation.StoreStaticField, 1, InAnother(Own)), Return],
            "not stored" => [Made, Row(CilOperation.Pop, 1), Return],
            "empty" => [Row(CilOperation.Nop, 0)],
            "the object alone" => [Made],
            _ => [Made, Store(Own), Return],
        };
        var program = new Program(code)
        {
            IsPure = fact != "its constructor runs other code",
            IsInitOnly = fact != "not readonly",
            IsStatic = fact != "not static",
            HasConstructor = fact != "no static constructor",
            IsReadable = fact != "a static constructor that cannot be read",
        };

        Assert.False(program.Reader().IsAlwaysSet(Own));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var p = new Program();
        Assert.Throws<ArgumentNullException>("fields", () => new StaticObjectReader(null!, p, p, p, Resolver.Instance, p, p));
        Assert.Throws<ArgumentNullException>("types", () => new StaticObjectReader(p, null!, p, p, Resolver.Instance, p, p));
        Assert.Throws<ArgumentNullException>("methods", () => new StaticObjectReader(p, p, null!, p, Resolver.Instance, p, p));
        Assert.Throws<ArgumentNullException>("methodBodies", () => new StaticObjectReader(p, p, p, null!, Resolver.Instance, p, p));
        Assert.Throws<ArgumentNullException>("calledMethods", () => new StaticObjectReader(p, p, p, p, null!, p, p));
        Assert.Throws<ArgumentNullException>("pureConstructors", () => new StaticObjectReader(p, p, p, p, Resolver.Instance, null!, p));
        Assert.Throws<ArgumentNullException>("ownFields", () => new StaticObjectReader(p, p, p, p, Resolver.Instance, p, null!));
    }

    private static CilOperand.FieldInstance InAnother(EntityKey field) =>
        new(new(new Program().GetField(field), CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Fixture", "<>c`1", false), [Point]), Square));

    private static Code Store(EntityKey field) => Row(CilOperation.StoreStaticField, 1, new CilOperand.Entity(field));

    // One type whose static constructor runs the code.
    private sealed class Program(params Code[] code) :
        IFieldRepository, ITypeRepository, IMethodRepository, ICalleeMethodBodyReader, IPureConstructorClassifier, IOwnStaticFieldClassifier
    {
        private static readonly MethodInstanceModel StaticConstructor = Method(".cctor", 61, 0, returns: false);

        internal bool IsPure { get; init; } = true;

        internal bool IsInitOnly { get; init; } = true;

        internal bool IsStatic { get; init; } = true;

        internal bool HasConstructor { get; init; } = true;

        internal bool IsReadable { get; init; } = true;

        internal int Reads { get; private set; }

        internal StaticObjectReader Reader() => new(this, this, this, this, Resolver.Instance, this, this);

        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, Lambdas, "<>9", CliValueKind.ManagedReference, IsStatic) { IsInitOnly = IsInitOnly };

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", "<>c", false, [], HasConstructor ? [StaticConstructor.Definition.Key] : []);

        public MethodDefinitionModel GetMethod(EntityKey key) => StaticConstructor.Definition;

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            body = IsReadable ? Body(StaticConstructor, code) : null;
            return IsReadable;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) => throw new NotSupportedException();

        // The type's fields are its own where they are named by their definition.
        public bool Classify(MethodDefinitionModel constructor, CliTypeIdentity? instantiation, CilInstruction access) =>
            constructor == StaticConstructor.Definition && instantiation is null && access.Operand is CilOperand.Entity;

        public bool Classify(MethodInstanceModel constructor) => IsPure && constructor.Definition == Constructor.Definition;
    }
}
