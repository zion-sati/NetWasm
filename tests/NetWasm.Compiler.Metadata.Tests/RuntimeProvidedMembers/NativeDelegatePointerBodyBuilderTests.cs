// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegatePointerBodyBuilderTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Callee = CliTypeIdentity.Named(Program, "", "Callee", false);

    // Of(target, the type's callback), with StubOf's address taken and left.
    [Fact]
    public void GivesTheDelegateItsTypesCallback()
    {
        var program = new Definitions(hasCallback: true);
        var method = Create(Callee);

        var body = new NativeDelegatePointerBodyBuilder(program, program).Build(method);

        Assert.Same(method, body!.MethodInstance);
        Assert.Equal(3, body.MaxStack);
        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadFunction, CilOperation.LoadFunction, CilOperation.Pop, CilOperation.Call,
            CilOperation.Return], body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([1, 2, 3, 4, 5, 6], body.Instructions.Select(instruction => instruction.NextOffset));
        MethodInstanceModel Named(int index) => Assert.IsType<CilOperand.MethodInstance>(body.Instructions[index].Operand).Value;
        Assert.Equal(("<native>InvokeCallback", Callee), (Named(1).Definition.Name, Named(1).DeclaringType));
        Assert.Equal(["StubOf", "Of"], [Named(2).Definition.Name, Named(4).Definition.Name]);
    }

    // A type with no callback, and no type at all, keep the method's own body, which throws.
    [Fact]
    public void OtherTypesKeepTheBodyThatThrows()
    {
        var program = new Definitions(hasCallback: true);
        var builder = new NativeDelegatePointerBodyBuilder(program, program);

        Assert.Null(builder.Build(Create()));
        var other = new Definitions(hasCallback: false);
        Assert.Null(new NativeDelegatePointerBodyBuilder(other, other).Build(Create(Callee)));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Definitions(hasCallback: true);

        Assert.Throws<ArgumentNullException>("callbacks", () => new NativeDelegatePointerBodyBuilder(null!, program));
        Assert.Throws<ArgumentNullException>("table", () => new NativeDelegatePointerBodyBuilder(program, null!));
        Assert.Throws<ArgumentNullException>("method", () => new NativeDelegatePointerBodyBuilder(program, program).Build(null!));
    }

    private static MethodInstanceModel Create(params CliTypeIdentity[] arguments)
    {
        var signature = new MethodSignatureModel(CliValueKind.NativeInt, [CliValueKind.ManagedReference]);
        return new(new(new(CoreLib, 0x06000001), new(CoreLib, 0x02000001), "Create", true, signature, 1) { GenericArity = arguments.Length },
            CliTypeIdentity.Named(CoreLib, "System.Runtime.InteropServices", "NativeDelegatePointer", false), [.. arguments], signature);
    }

    private sealed class Definitions(bool hasCallback) : INativeCallbackFinder, INativeDelegatePointerMemberFinder
    {
        public MethodDefinitionModel? Find(CliTypeIdentity type)
        {
            Assert.Equal(Callee, type);
            return hasCallback
                ? new(new(Program, 0x06000003), new(Program, 0x02000002), "<native>InvokeCallback", true, new MethodSignatureModel(CliValueKind.Void, []), 0)
                : null;
        }

        public MethodInstanceModel Find(string name)
        {
            var signature = new MethodSignatureModel(CliValueKind.NativeInt, [CliValueKind.NativeInt]);
            return new(new(new(CoreLib, 0x06000009), new(CoreLib, 0x02000001), name, true, signature, 1), Callee, [], signature);
        }
    }
}
