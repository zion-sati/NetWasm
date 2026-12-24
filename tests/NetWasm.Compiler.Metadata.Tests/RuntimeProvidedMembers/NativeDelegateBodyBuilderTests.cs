// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegateBodyBuilderTests
{
    private const string Interop = "System.Runtime.InteropServices";
    private const string Table = "NativeDelegatePointer";
    private const string Wrapper = "NativeFunctionPointerWrapper";
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Callee = CliTypeIdentity.Named(Program, "", "Callee", false);
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    // new Callee(wrapper, stub)
    [Fact]
    public void CreatesADelegateOverItsTypesStub()
    {
        var program = new Definitions(hasStub: true);
        var method = Method(Interop, Wrapper, "CreateDelegate", Callee);

        var body = Builder(program).Build(method);

        Assert.Same(method, body!.MethodInstance);
        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadFunction, CilOperation.NewObject, CilOperation.Return],
            body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([0, 1, 2, 3], body.Instructions.Select(instruction => instruction.Offset));
        Assert.Equal([1, 2, 3, 4], body.Instructions.Select(instruction => instruction.NextOffset));
        var target = Assert.IsType<CilOperand.MethodInstance>(body.Instructions[1].Operand).Value;
        var constructor = Assert.IsType<CilOperand.MethodInstance>(body.Instructions[2].Operand).Value;
        Assert.Equal(("<native>Invoke", Callee), (target.Definition.Name, target.DeclaringType));
        Assert.Equal((".ctor", Callee), (constructor.Definition.Name, constructor.DeclaringType));
    }

    // Any other type, and none, keep the method's own body, which throws.
    [Fact]
    public void OtherTypesKeepTheBodyThatThrows()
    {
        Assert.Null(Builder(new(hasStub: false)).Build(Method(Interop, Wrapper, "CreateDelegate", Callee)));
        Assert.Null(Builder(new(hasStub: true)).Build(Method(Interop, Wrapper, "CreateDelegate")));
    }

    [Theory]
    [InlineData(Wrapper, "GetDelegateForFunctionPointer", false)]
    [InlineData(Wrapper, "GetDelegateForFunctionPointer", true)]
    [InlineData(Table, "GetFunctionPointerForDelegate", false)]
    [InlineData(Table, "GetFunctionPointerForDelegate", true)]
    public void WhetherOneCanExistIsAnsweredForTheProgram(string type, string conversion, bool used)
    {
        var body = Builder(new(hasStub: false), used ? conversion : null).Build(Method(Interop, type, "CanExist"));

        if (used)
        {
            Assert.Null(body);
            return;
        }
        Assert.Equal(new CilOperand.ConstantI4(0), body!.Instructions[0].Operand);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Return], body.Instructions.Select(instruction => instruction.Operation));
    }

    // A pointer to a delegate is another builder's, which may leave the method its own body.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APointersBodyIsThePointerBuilders(bool provides)
    {
        var method = Method(Interop, Table, "Create", Callee);
        var pointers = new Pointers(provides);

        var body = Builder(new(hasStub: true), pointers: pointers).Build(method);

        Assert.Same(method, pointers.Asked);
        Assert.Same(pointers.Body, body);
    }

    [Theory]
    [InlineData(Interop, Wrapper, "Of")]
    [InlineData(Interop, "Marshal", "CreateDelegate")]
    [InlineData("System", Wrapper, "CanExist")]
    public void OtherMethodsKeepTheirOwnBodies(string @namespace, string type, string name) =>
        Assert.Null(Builder(new(hasStub: true)).Build(Method(@namespace, type, name, Callee)));

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Definitions(hasStub: true);

        Assert.Throws<ArgumentNullException>("types", () => new NativeDelegateBodyBuilder(null!, program, program, new Uses(null), Snapshot, new Pointers(false)));
        Assert.Throws<ArgumentNullException>("definitions", () => new NativeDelegateBodyBuilder(program, null!, program, new Uses(null), Snapshot, new Pointers(false)));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeDelegateBodyBuilder(program, program, null!, new Uses(null), Snapshot, new Pointers(false)));
        Assert.Throws<ArgumentNullException>("uses", () => new NativeDelegateBodyBuilder(program, program, program, null!, Snapshot, new Pointers(false)));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeDelegateBodyBuilder(program, program, program, new Uses(null), null!, new Pointers(false)));
        Assert.Throws<ArgumentNullException>("callbacks", () => new NativeDelegateBodyBuilder(program, program, program, new Uses(null), Snapshot, null!));
        Assert.Throws<ArgumentNullException>("method", () => Builder(program).Build(null!));
    }

    private static NativeDelegateBodyBuilder Builder(Definitions program, string? used = null, Pointers? pointers = null) =>
        new(program, program, program, new Uses(used), Snapshot, pointers ?? new Pointers(false));

    private static MethodInstanceModel Method(string @namespace, string type, string name, params CliTypeIdentity[] arguments)
    {
        var signature = new MethodSignatureModel(CliValueKind.ManagedReference, [CliValueKind.ManagedReference]);
        var definition = new MethodDefinitionModel(new(CoreLib, 0x06000001), new(CoreLib, 0x02000001), name, true, signature, 1)
        {
            GenericArity = arguments.Length,
        };
        return new(definition, CliTypeIdentity.Named(CoreLib, @namespace, type, false), [.. arguments], signature);
    }

    // A program that makes one of the two conversions, or none.
    private sealed class Uses(string? used) : INativeDelegateUseFinder
    {
        public bool Finds(MetadataCompilationSnapshot snapshot, string conversion)
        {
            Assert.Same(Snapshot, snapshot);
            return conversion == used;
        }
    }

    private sealed class Pointers(bool provides) : INativeDelegatePointerBodyBuilder
    {
        public MethodInstanceModel? Asked { get; private set; }
        public CilMethodBody? Body { get; private set; }

        public CilMethodBody? Build(MethodInstanceModel method)
        {
            Asked = method;
            return Body = provides ? new(method.Definition, 1, [], []) : null;
        }
    }

    // A type with a constructor and Invoke, whose stub is the third method.
    private sealed class Definitions(bool hasStub) : INativeDelegateTypeFinder, ITypeDefinitionResolver, IMethodRepository
    {
        private static readonly EntityKey Type = new(Program, 0x02000002);
        private static readonly EntityKey Stub = new(Program, 0x06000003);

        public MethodDefinitionModel? Find(CliTypeIdentity type) => hasStub ? GetMethod(new(Program, 0x06000002)) : null;

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(Type, "", "Callee", false, [], [new(Program, 0x06000001), new(Program, 0x06000002)]);

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            var name = key.MetadataToken switch { 0x06000001 => ".ctor", 0x06000002 => "Invoke", _ => "<native>Invoke" };
            return new(key, Type, name, key == Stub, new MethodSignatureModel(CliValueKind.Void, []), 0)
            {
                NativeDelegateStub = hasStub && name == "Invoke" ? Stub : null,
            };
        }
    }
}
