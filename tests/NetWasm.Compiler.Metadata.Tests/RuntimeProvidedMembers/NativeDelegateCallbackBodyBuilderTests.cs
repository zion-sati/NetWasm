// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegateCallbackBodyBuilderTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly EntityKey Invoke = new(Program, 0x06000002);
    private static readonly EntityKey Stub = new(Program, 0x06000004);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Callee = CliTypeIdentity.Named(Program, "", "Callee", false);

    // ((Callee)DelegateOf(pointer)).Invoke(the arguments before the pointer)
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void InvokesTheDelegateThePointerStandsFor(int arguments)
    {
        var methods = new Methods([.. Enumerable.Repeat(Int32, arguments)]);
        var method = Callback(arguments, Invoke);

        var body = Builder(methods).Build(method);

        Assert.Same(method, body.MethodInstance);
        Assert.Equal(arguments + 4, body.MaxStack);
        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.Call, CilOperation.CastClass,
                .. Enumerable.Repeat(CilOperation.LoadArgument, arguments), CilOperation.CallVirtual,
                CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.Return],
            body.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal([arguments, .. Enumerable.Range(0, arguments), 0, 0],
            body.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.Index>().Select(index => index.Value));
        Assert.Equal(new CilOperand.TypeIdentity(Callee), body.Instructions[2].Operand);
        var called = body.Instructions.Select(instruction => instruction.Operand).OfType<CilOperand.MethodInstance>().Select(called => called.Value).ToArray();
        Assert.Equal(["DelegateOf", "Invoke"], called.Select(target => target.Definition.Name));
        Assert.Equal(Callee, called[1].DeclaringType);
    }

    // What native code passes converts before the call, and what is by reference converts back after it.
    [Fact]
    public void ConvertsAroundTheCall()
    {
        var body = Builder(new Methods([CliTypeIdentity.ManagedByReference(CliTypeIdentity.Primitive("bool", CliValueKind.I4))])).Build(Callback(1, Invoke));

        var operations = body.Instructions.Select(instruction => instruction.Operation).ToArray();
        var call = Array.IndexOf(operations, CilOperation.CallVirtual);
        Assert.InRange(Array.IndexOf(operations, CilOperation.LoadObject), 0, Array.IndexOf(operations, CilOperation.Call));
        Assert.True(Array.IndexOf(operations, CilOperation.StoreObject) > call);
        Assert.Equal(2, body.LocalSignatureTypes.Length);
    }

    // The memory for the result is known before the delegate is called.
    [Fact]
    public void AStructResultIsWrittenWhereNativeCodeSays()
    {
        var source = new NativeStructSource();
        var flagged = source.Add("Flagged", fields: [("A", Int32, null), ("B", CliTypeIdentity.Primitive("bool", CliValueKind.I4), null)]);

        var body = Builder(new Methods([], flagged, source), source).Build(Callback(1, Invoke));

        Assert.Equal([CilOperation.LoadArgument, CilOperation.StoreLocal, CilOperation.LoadArgument, CilOperation.Call],
            body.Instructions.Take(4).Select(instruction => instruction.Operation));
        Assert.Equal(CilOperation.StoreObject, body.Instructions[^2].Operation);
    }

    [Fact]
    public void AnyOtherMethodIsRejected() =>
        Assert.Throws<ArgumentException>("method", () => Builder(new Methods([Int32])).Build(Callback(1, null)));

    [Fact]
    public void ItsInputsAreRequired()
    {
        var methods = new Methods([]);
        var classifier = Classifier();
        var layout = new CilBodyLayout();

        Assert.Throws<ArgumentNullException>("methods", () => new NativeDelegateCallbackBodyBuilder(null!, methods, classifier, layout));
        Assert.Throws<ArgumentNullException>("table", () => new NativeDelegateCallbackBodyBuilder(methods, null!, classifier, layout));
        Assert.Throws<ArgumentNullException>("classifier", () => new NativeDelegateCallbackBodyBuilder(methods, methods, null!, layout));
        Assert.Throws<ArgumentNullException>("layout", () => new NativeDelegateCallbackBodyBuilder(methods, methods, classifier, null!));
        Assert.Throws<ArgumentNullException>("method", () => Builder(methods).Build(null!));
    }

    private static NativeDelegateCallbackBodyBuilder Builder(Methods methods, NativeStructSource? source = null) =>
        new(methods, methods, Classifier(source), new CilBodyLayout());

    private static NativeCallbackClassifier Classifier(NativeStructSource? source = null) => new(ConversionStubs.Members(),
        new NativeStructCopierFactory(new NativeStructLayoutPlannerFactory().Create(source ?? new NativeStructSource())),
        new NamedDelegateTypes(), new NoArrays());

    private static MethodInstanceModel Callback(int arguments, EntityKey? invoke)
    {
        var signature = new MethodSignatureModel(CliValueKind.I4, [.. Enumerable.Repeat(CliValueKind.I4, arguments), CliValueKind.NativeInt]);
        return new(new(new(Program, 0x06000003), new(Program, 0x02000002), "<native>InvokeCallback", true, signature, 0)
        {
            NativeDelegateCallbackOf = invoke,
        }, Callee, [], signature);
    }

    private sealed class NoArrays : INativeCallbackArrayClassifier
    {
        public NativeArgumentStreams Classify(int parameter, int leading, MethodSignatureModel invoke, NativeImportDeclaration declaration,
            string method) => throw new InvalidOperationException();
    }

    private sealed class Methods(ImmutableArray<CliTypeIdentity> parameters, CliTypeIdentity? result = null, NativeStructSource? source = null) : IMethodRepository, INativeDelegatePointerMemberFinder
    {
        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            var signature = new MethodSignatureModel(result ?? Int32, parameters);
            if (key == Invoke)
                return new(key, new(Program, 0x02000002), "Invoke", false, signature, 0) { NativeDelegateStub = Stub };
            Assert.Equal(Stub, key);
            var declaration = new NativeImportDeclaration(string.Empty, string.Empty, default, IsVarArg: false, HasMarshalling: false, null);
            return new(key, new(Program, 0x02000002), "<native>Invoke", true, signature, 0)
            {
                NativeMarshallingStub = new(key)
                {
                    FunctionPointer = new(new NativeMarshallingStubPlanner().Plan(signature, declaration,
                        source is null ? null : new NativeStructLayoutPlannerFactory().Create(source)) ?? signature, declaration),
                },
            };
        }

        public MethodInstanceModel Find(string name)
        {
            var signature = new MethodSignatureModel(CliValueKind.ManagedReference, [CliValueKind.NativeInt]);
            return new(new(new(Program, 0x06000009), new(Program, 0x02000003), name, true, signature, 1), Callee, [], signature);
        }
    }
}
