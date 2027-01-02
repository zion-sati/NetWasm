// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeMarshallingStubBodyBuilderTests
{
    // Only a method the reader made a marshalling stub has a stub body; nothing else is consulted first.
    [Fact]
    public void RejectsAMethodThatIsNotAStub()
    {
        var assembly = new AssemblyIdentity("Stubs");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Plain", true,
            new(CliValueKind.Void, []), 0);
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(assembly, "Stubs", "Holder", false), [],
            definition.Signature);
        var builder = new NativeMarshallingStubBodyBuilder(null!, () => throw new InvalidOperationException(), new CilBodyLayout(),
            new NativeMarshallingStubPlanner(), new NoLastError(), new Pointer());

        var exception = Assert.Throws<ArgumentException>(() => builder.Build(method));

        Assert.Equal("method", exception.ParamName);
        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
    }

    // A call into a C variadic function loads its fixed arguments and then the address of a buffer holding the rest,
    // each stored as its native type: a string as the pointer its stub passes, an int as itself.
    [Theory]
    [InlineData(true, "nativeint")]
    [InlineData(false, "i4")]
    public void AVariadicCallPassesItsFixedArgumentsAndThenTheBufferOfTheRest(bool text, string stored)
    {
        var assembly = new AssemblyIdentity("Stubs");
        var int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var rest = text ? CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false) : int32;
        var import = new NativeImportDeclaration("mule", "printf", default, IsVarArg: false, HasMarshalling: false, null);
        var native = new MethodDefinitionModel(new(assembly, 0x06000002), new(assembly, 0x02000001), "printf", true,
            new MethodSignatureModel(int32, [int32, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)]), 0)
        {
            NativeImport = import,
        };
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [int32, rest]);
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Print", true,
            signature, 0)
        {
            NativeMarshallingStub = new(native.Key) { Variadic = new(1) },
        };
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(assembly, "Stubs", "Holder", false), [], signature);
        var builder = new NativeMarshallingStubBodyBuilder(new Methods(native), () => new PassingClassifier(), new CilBodyLayout(),
            new NativeMarshallingStubPlanner(), new NoLastError(), new Pointer());

        var body = builder.Build(method);

        var instructions = body.Instructions;
        var call = instructions.Single(instruction => instruction.Operation == CilOperation.Call);
        var beforeCall = instructions[..instructions.IndexOf(call)];
        Assert.Contains(beforeCall, instruction => instruction.Operation == CilOperation.LocalAllocate);
        // The fixed argument, then the buffer.
        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadLocal], beforeCall[^2..].Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(0), beforeCall[^2].Operand);
        Assert.All(instructions.Where(instruction => instruction.Operation == CilOperation.StoreObject),
            instruction => Assert.Equal($"primitive:{stored}", ((CilOperand.TypeIdentity)instruction.Operand).Value.CanonicalName));
        Assert.Equal(7, body.MaxStack);
    }

    // The pieces in the order desktop .NET's IL stub runs them: marshal, prepare the result, load, call, store the result,
    // unmarshal; the cleanup, when there is any, in a finally; then the result. Each piece is a constant, by its place.
    [Theory]
    [InlineData(false, false, "1 2 3 4 Call 5 6 8 Return")]
    [InlineData(false, true, "1 2 3 4 Call 5 6 Leave 7 EndFinally 8 Return")]
    [InlineData(true, false, "1 2 3 4 LoadArgument CallIndirect 5 6 8 Return")]
    public void ACallsPiecesRunInOrder(bool throughPointer, bool cleanup, string order)
    {
        var assembly = new AssemblyIdentity("Stubs");
        var int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var nativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
        var import = new NativeImportDeclaration("mule", "f", default, IsVarArg: false, HasMarshalling: false, null);
        var native = new MethodDefinitionModel(new(assembly, 0x06000002), new(assembly, 0x02000001), "f", true, new(int32, [int32]), 0)
        {
            NativeImport = import,
        };
        var signature = new MethodSignatureModel(int32, throughPointer ? [int32, nativeInt] : [int32]);
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "F", true, signature, 0)
        {
            NativeMarshallingStub = new(native.Key) { FunctionPointer = throughPointer ? new(native.Signature, import) : null },
        };
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(assembly, "Stubs", "Holder", false), [], signature);
        var classifier = new NumberedClassifier(cleanup);

        var body = new NativeMarshallingStubBodyBuilder(new Methods(native), () => classifier, new CilBodyLayout(),
            new NativeMarshallingStubPlanner(), new NoLastError(), new Pointer()).Build(method);

        Assert.Equal(order, string.Join(' ', body.Instructions.Select(instruction =>
            instruction.Operand is CilOperand.ConstantI4 { Value: var piece } ? piece.ToString(CultureInfo.InvariantCulture) : instruction.Operation.ToString())));
        Assert.Equal([int32], classifier.Asked!.Signature.ParameterSignatureTypes);
        Assert.Equal([CliValueKind.I4], body.Locals);
        Assert.Same(import, classifier.Import);
        Assert.Same(native.Signature, classifier.Native);
        Assert.Equal(cleanup ? [CilExceptionRegionKind.Finally] : [], body.ExceptionRegions.Select(region => region.Kind));
        if (throughPointer)
        {
            var call = body.Instructions.Single(instruction => instruction.Operation == CilOperation.CallIndirect);
            Assert.Equal(new CilOperand.CallSite(native.Signature, Unmanaged: true), call.Operand);
            Assert.Equal(new CilOperand.Index(1), body.Instructions.Single(instruction => instruction.Operation == CilOperation.LoadArgument).Operand);
        }
    }

    // SetLastError's pieces sit right around the call: errno is cleared after everything the stub prepares, and read
    // before the result is stored or anything is unmarshalled. A variadic call clears it once its buffer is filled.
    [Theory]
    [InlineData(false, "1 2 10 3 4 Call 11 5 6 8 Return")]
    [InlineData(true, "1 2 10 LoadLocal Call 11 5 6 8 Return")]
    public void TheLastErrorIsClearedAndReadRightAroundTheCall(bool variadic, string order)
    {
        var assembly = new AssemblyIdentity("Stubs");
        var int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var import = new NativeImportDeclaration("mule", "f", default, IsVarArg: false, HasMarshalling: false, null);
        var native = new MethodDefinitionModel(new(assembly, 0x06000002), new(assembly, 0x02000001), "f", true, new(int32, [int32]), 0)
        {
            NativeImport = import,
        };
        var signature = new MethodSignatureModel(int32, [int32]);
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "F", true, signature, 0)
        {
            NativeMarshallingStub = new(native.Key) { Variadic = variadic ? new(0) : null },
        };
        var method = new MethodInstanceModel(definition, CliTypeIdentity.Named(assembly, "Stubs", "Holder", false), [], signature);
        var lastErrors = new NumberedLastError();

        var body = new NativeMarshallingStubBodyBuilder(new Methods(native), () => new NumberedClassifier(cleanup: false),
            new CilBodyLayout(), new NativeMarshallingStubPlanner(), lastErrors, new Pointer()).Build(method);

        var pieces = body.Instructions.Select(instruction => instruction.Operand is CilOperand.ConstantI4 { Value: var piece }
            ? piece.ToString(CultureInfo.InvariantCulture) : instruction.Operation.ToString()).ToArray();
        // The buffer's own steps, which vary with what it holds, run between the prepared result and the clear.
        var filled = Array.IndexOf(pieces, "10");
        Assert.Equal(order, string.Join(' ', [.. pieces[..2], .. pieces[filled..]]));
        Assert.Same(import, lastErrors.Asked);
    }

    // A delegate's stub gets the object holding the pointer first: every argument the marshallers number comes one later, and
    // the pointer is read from the object after the arguments are on the stack.
    [Fact]
    public void ADelegatesStubReadsItsPointerFromItsFirstArgument()
    {
        var body = DelegateStub(unsupported: null);

        Assert.Equal("LoadArgument 1, LoadArgumentAddress 2, StoreArgument 1, LoadArgument 0, LoadField, CallIndirect, Return",
            string.Join(", ", body.Instructions.Select(instruction => instruction.Operand is CilOperand.Index { Value: var index }
                ? $"{instruction.Operation} {index}" : instruction.Operation.ToString())));
        Assert.Equal(new CilOperand.FieldInstance(Pointer.Field), body.Instructions.Single(instruction => instruction.Operation == CilOperation.LoadField).Operand);
    }

    [Fact]
    public void ADelegatesUnsupportedConventionIsReported()
    {
        var exception = Assert.Throws<CompilerException>(() => DelegateStub("calling convention 'FastCall' is not supported"));

        Assert.Equal(DiagnosticCode.NativeInterop, exception.Diagnostic.Code);
        Assert.Contains("FastCall", exception.Message, StringComparison.Ordinal);
    }

    private static CilMethodBody DelegateStub(string? unsupported)
    {
        var assembly = new AssemblyIdentity("Stubs");
        var int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var native = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [int32, int32]);
        var key = new EntityKey(assembly, unchecked((int)0x86000001));
        var signature = new MethodSignatureModel(native.ReturnSignatureType, [CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), int32, int32]);
        var definition = new MethodDefinitionModel(key, new(assembly, 0x02000001), "<native>Invoke", true, signature, 0)
        {
            NativeMarshallingStub = new(key)
            {
                FunctionPointer = new(native, new(string.Empty, string.Empty, default, IsVarArg: false, HasMarshalling: false, unsupported)) { HeldByFirstArgument = true },
            },
        };
        return new NativeMarshallingStubBodyBuilder(new Methods(definition), () => new ArgumentClassifier(), new CilBodyLayout(),
                new NativeMarshallingStubPlanner(), new NoLastError(), new Pointer())
            .Build(new(definition, CliTypeIdentity.Named(assembly, "Stubs", "Callee", false), [], signature));
    }

    [Fact]
    public void ItsPointerFinderIsRequired() =>
        Assert.Throws<ArgumentNullException>("pointers", () => new NativeMarshallingStubBodyBuilder(null!, () => null!, null!, null!, new NoLastError(), null!));

    [Fact]
    public void ItsLastErrorPlannerIsRequired() =>
        Assert.Throws<ArgumentNullException>("lastErrors", () => new NativeMarshallingStubBodyBuilder(null!, () => null!, null!, null!, null!, null!));

    private sealed class Pointer : INativeDelegatePointerFinder
    {
        public static readonly FieldInstanceModel Field = new(
            new(new(new("CoreLib"), 0x04000001), new(new("CoreLib"), 0x02000001), "NativeFunctionPointer", CliValueKind.NativeInt, false),
            CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), CliTypeIdentity.FromStackKind(CliValueKind.NativeInt));

        public FieldInstanceModel Find() => Field;
    }

    // Uses the first argument by value and stores into it, and the second by address; the stub's own parameters are asked for.
    private sealed class ArgumentClassifier : INativeMarshallingClassifier
    {
        public NativeStubStreams Classify(MethodInstanceModel stub, NativeImportDeclaration import, MethodSignatureModel native)
        {
            Assert.Equal(native.ParameterSignatureTypes, stub.Signature.ParameterSignatureTypes);
            return new(
                [
                    new([], [], [CilBodyElements.Argument(0)], [], []),
                    new([], [], [CilBodyElements.Op(CilOperation.LoadArgumentAddress, new CilOperand.Index(1)),
                        CilBodyElements.Op(CilOperation.StoreArgument, new CilOperand.Index(0))], [], []),
                ],
                new([], [], [], []));
        }
    }

    private sealed class NoLastError : INativeLastErrorPlanner
    {
        public NativeLastErrorStreams Plan(NativeImportDeclaration import) => NativeLastErrorStreams.None;
    }

    private sealed class NumberedLastError : INativeLastErrorPlanner
    {
        public NativeImportDeclaration? Asked { get; private set; }

        public NativeLastErrorStreams Plan(NativeImportDeclaration import)
        {
            Asked = import;
            return new([CilBodyElements.Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(10))],
                [CilBodyElements.Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(11))]);
        }
    }

    private sealed class Methods(MethodDefinitionModel native) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => native;
    }

    // Passes each argument as it is and returns nothing.
    private sealed class PassingClassifier : INativeMarshallingClassifier
    {
        public NativeStubStreams Classify(MethodInstanceModel stub, NativeImportDeclaration import, MethodSignatureModel native) =>
            new([.. stub.Signature.ParameterSignatureTypes.Select((_, index) =>
                    new NativeArgumentStreams([], [], [CilBodyElements.Argument(index)], [], []))],
                new NativeResultStreams([], [], [], []));
    }

    // Every stream one numbered constant, and what it was asked to classify.
    private sealed class NumberedClassifier(bool cleanup) : INativeMarshallingClassifier
    {
        private static readonly CilBodyLocal Result = new(CliTypeIdentity.FromStackKind(CliValueKind.I4));

        public MethodInstanceModel? Asked { get; private set; }
        public NativeImportDeclaration? Import { get; private set; }
        public MethodSignatureModel? Native { get; private set; }

        public NativeStubStreams Classify(MethodInstanceModel stub, NativeImportDeclaration import, MethodSignatureModel native)
        {
            (Asked, Import, Native) = (stub, import, native);
            return new([new NativeArgumentStreams([], [Piece(1)], [Piece(4)], [Piece(6)], cleanup ? [Piece(7)] : [])],
                new NativeResultStreams([Result], [Piece(2)], [Piece(5)], [Piece(8)]) { Leading = [Piece(3)] });
        }

        private static CilBodyElement Piece(int number) => CilBodyElements.Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(number));
    }
}
