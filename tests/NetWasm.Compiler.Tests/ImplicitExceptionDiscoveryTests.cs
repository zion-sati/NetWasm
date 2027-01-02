// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System.Collections.Immutable;

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Tests;

public sealed class ImplicitExceptionDiscoveryTests
{
    [Theory]
    [InlineData(CilOperation.AddChecked)]
    [InlineData(CilOperation.AddCheckedUnsigned)]
    [InlineData(CilOperation.SubtractChecked)]
    [InlineData(CilOperation.SubtractCheckedUnsigned)]
    [InlineData(CilOperation.MultiplyChecked)]
    [InlineData(CilOperation.MultiplyCheckedUnsigned)]
    public void CheckedBinaryOperationsRequireManagedOverflowException(
        CilOperation operation)
    {
        var discovered = new ImplicitExceptionDiscovery(
                new UnusedMethodRepository(),
                new UnusedSymbolFormatter(),
                RuntimeExceptions(), new VectorCallClassifier())
            .Discover(new CilInstruction(0, 1, operation, new CilOperand.None()));

        var requirement = Assert.Single(discovered);

        Assert.Equal(ManagedExceptionKind.Overflow, requirement.Kind);
        Assert.Equal("System.OverflowException", requirement.TypeName);
    }

    [Fact]
    public void ValueTypeElementAddressesNeedNoCovarianceCheck()
    {
        var discovered = new ImplicitExceptionDiscovery(
                new UnusedMethodRepository(),
                new UnusedSymbolFormatter(),
                RuntimeExceptions(), new VectorCallClassifier())
            .Discover(new CilInstruction(0, 1, CilOperation.LoadArrayElementAddress,
                new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("i4", CliValueKind.I4))));

        Assert.DoesNotContain(discovered, requirement => requirement.Kind == ManagedExceptionKind.ArrayTypeMismatch);
    }

    [Theory]
    [InlineData(CilOperation.NewObject, ManagedExceptionKind.OutOfMemory)]
    [InlineData(CilOperation.Box, ManagedExceptionKind.OutOfMemory)]
    [InlineData(CilOperation.Unbox, ManagedExceptionKind.NullReference, ManagedExceptionKind.InvalidCast)]
    [InlineData(CilOperation.UnboxAny, ManagedExceptionKind.NullReference, ManagedExceptionKind.InvalidCast)]
    [InlineData(CilOperation.ConvertNumeric, ManagedExceptionKind.Overflow)]
    [InlineData(CilOperation.NewArray, ManagedExceptionKind.OutOfMemory,
        ManagedExceptionKind.Overflow)]
    [InlineData(CilOperation.NewRectangularArray, ManagedExceptionKind.OutOfMemory,
        ManagedExceptionKind.Overflow)]
    [InlineData(CilOperation.NewBoundedRectangularArray, ManagedExceptionKind.OutOfMemory,
        ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange)]
    [InlineData(CilOperation.LoadField, ManagedExceptionKind.NullReference)]
    [InlineData(CilOperation.StoreField, ManagedExceptionKind.NullReference)]
    [InlineData(CilOperation.LoadArrayLength, ManagedExceptionKind.NullReference)]
    [InlineData(CilOperation.CompareExchange, ManagedExceptionKind.NullReference)]
    [InlineData(CilOperation.LoadArrayElementReference, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange)]
    [InlineData(CilOperation.LoadArrayElement, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange)]
    [InlineData(CilOperation.LoadArrayElementAddress, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.ArrayTypeMismatch)]
    [InlineData(CilOperation.StoreArrayElementReference, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.ArrayTypeMismatch)]
    [InlineData(CilOperation.StoreArrayElement, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.ArrayTypeMismatch)]
    [InlineData(CilOperation.StoreRectangularArrayElement, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.ArrayTypeMismatch)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.ArrayTypeMismatch)]
    [InlineData(CilOperation.LoadStaticDataElement, ManagedExceptionKind.IndexOutOfRange)]
    [InlineData(CilOperation.Divide, ManagedExceptionKind.DivideByZero,
        ManagedExceptionKind.Overflow)]
    [InlineData(CilOperation.DivideUnsigned, ManagedExceptionKind.DivideByZero)]
    [InlineData(CilOperation.Remainder, ManagedExceptionKind.DivideByZero,
        ManagedExceptionKind.Overflow)]
    [InlineData(CilOperation.RemainderUnsigned, ManagedExceptionKind.DivideByZero)]
    [InlineData(CilOperation.CheckFinite, ManagedExceptionKind.Overflow)]
    [InlineData(CilOperation.CastClass, ManagedExceptionKind.InvalidCast)]
    [InlineData(CilOperation.CallIndirect, ManagedExceptionKind.DispatchMiss)]
    [InlineData(CilOperation.LoadVirtualFunction, ManagedExceptionKind.NullReference, ManagedExceptionKind.DispatchMiss)]
    [InlineData(CilOperation.MaterializeType, ManagedExceptionKind.OutOfMemory)]
    [InlineData(CilOperation.MaterializeMethod, ManagedExceptionKind.Argument)]
    [InlineData(CilOperation.MaterializeField, ManagedExceptionKind.Argument)]
    [InlineData(CilOperation.GetObjectType, ManagedExceptionKind.NullReference,
        ManagedExceptionKind.OutOfMemory)]
    [InlineData(CilOperation.Throw, ManagedExceptionKind.NullReference)]
    public void DiscoveryReportsTheOperationSpecificManagedExceptions(
        CilOperation operation,
        params ManagedExceptionKind[] expected)
    {
        var instruction = new CilInstruction(
            0,
            1,
            operation,
            operation == CilOperation.ConvertNumeric
                ? new CilOperand.NumericConversion(32, false, true, false, false)
                : new CilOperand.None());
        var discovered = Discover(instruction);

        Assert.Equal(expected, discovered.Select(requirement => requirement.Kind));
    }

    // A dispatch miss stops the program, allocating no exception, so its requirement names no exception type.
    [Fact]
    public void AStopNamesNoExceptionType()
    {
        var requirement = Assert.Single(Discover(new CilInstruction(0, 1, CilOperation.CallIndirect, new CilOperand.None())));

        Assert.Equal(ManagedExceptionKind.DispatchMiss, requirement.Kind);
        Assert.Null(requirement.TypeName);
        Assert.True(RuntimeExceptionGetters.Stops(requirement.Kind));
        Assert.False(RuntimeExceptionGetters.Stops(ManagedExceptionKind.InvalidCast));
    }

    [Fact]
    public void DiscoveryRecognizesSpecialStringCalls()
    {
        var discovery = new ImplicitExceptionDiscovery(
            new ConfigurableMethodRepository(),
            new StringSymbolFormatter(),
            RuntimeExceptions(
                (new EntityKey(Assembly, 3), RuntimeIntrinsic.StringCharacterAt),
                (new EntityKey(Assembly, 4), RuntimeIntrinsic.StringLength)), new VectorCallClassifier());

        Assert.Empty(discovery.Discover(new CilInstruction(
            0,
            1,
            CilOperation.Nop,
            new CilOperand.None())));

        var call = new MethodDefinitionModel(
            new EntityKey(Assembly, 3),
            new EntityKey(Assembly, 4),
            "get_Chars",
            true,
                MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4),
            0);
        var virtualCall = discovery.Discover(new CilInstruction(
            0,
            1,
            CilOperation.CallVirtual,
            new CilOperand.MethodInstance(new MethodInstanceModel(
                call,
                CliTypeIdentity.Named(
                    Assembly,
                    "System",
                    "String",
                    isValueType: false),
                [],
                call.Signature))));
        Assert.Equal(
            [
                ManagedExceptionKind.NullReference,
                ManagedExceptionKind.DispatchMiss,
                ManagedExceptionKind.IndexOutOfRange,
            ],
            virtualCall.Select(requirement => requirement.Kind));

        var length = call with
        {
            Key = new EntityKey(Assembly, 4),
            Name = "get_Length",
        };
        var lengthCall = discovery.Discover(new CilInstruction(
            0,
            1,
            CilOperation.Call,
            new CilOperand.Entity(length.Key)));
        Assert.Equal(
            [ManagedExceptionKind.NullReference],
            lengthCall.Select(requirement => requirement.Kind));
    }

    [Theory]
    [InlineData("System.Array", "GetLength", true)]
    [InlineData("System.Array", "Other", false)]
    [InlineData("Other", "GetLength", false)]
    public void VirtualArrayLengthRequiresBoundsValidation(string declaringName, string name, bool bounds)
    {
        var method = new MethodDefinitionModel(new(Assembly, 41), new(Assembly, 42), name, false,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4), 0);
        var discovery = new ImplicitExceptionDiscovery(new SingleMethodRepository(method),
            new FixedTypeSymbolFormatter(declaringName),
            RuntimeExceptions(), new VectorCallClassifier());

        var exceptions = discovery.Discover(new(0, 1, CilOperation.CallVirtual, new CilOperand.Entity(method.Key)));

        Assert.Equal(bounds ? 3 : 2, exceptions.Length);
        Assert.Equal(bounds, exceptions.Any(item => item.Kind == ManagedExceptionKind.IndexOutOfRange));
        Assert.Equal([ManagedExceptionKind.OutOfMemory],
            discovery.Discover(new(0, 1, CilOperation.NewObject, new CilOperand.Entity(method.Key)))
                .Select(item => item.Kind));
    }

    [Fact]
    public void DiscoveryLeavesUnmanagedAndUncheckedOperationsUnchanged()
    {
        var uncheckedConversion = new CilInstruction(
            0,
            1,
            CilOperation.ConvertNumeric,
            new CilOperand.NumericConversion(32, false, false, false, false));
        var nonEntityCall = new CilInstruction(
            0,
            1,
            CilOperation.Call,
            new CilOperand.None());

        Assert.Empty(Discover(uncheckedConversion));
        Assert.Empty(Discover(nonEntityCall));
        Assert.Empty(Discover(new CilInstruction(0, 1, CilOperation.Add, new CilOperand.None())));
        Assert.Empty(Discover(new CilInstruction(0, 1, CilOperation.ConvertNumeric, new CilOperand.None())));
        Assert.Equal(2, Discover(new CilInstruction(0, 1, CilOperation.CallVirtual, new CilOperand.None())).Length);
    }

    [Theory]
    [InlineData("Alloc")]
    [InlineData("Realloc")]
    [InlineData("AlignedAllocCore")]
    [InlineData("AlignedReallocCore")]
    public void NativeAllocationCallsRequireOutOfMemoryException(string methodName)
    {
        var method = new MethodDefinitionModel(
            new EntityKey(Assembly, 20),
            new EntityKey(Assembly, 21),
            methodName,
            true,
            MethodSignatureModel.Create(CliValueKind.NativeInt, CliValueKind.NativeInt),
            0);
        var discovery = new ImplicitExceptionDiscovery(
            new SingleMethodRepository(method),
            new NativeMemorySymbolFormatter(),
            RuntimeExceptions((method.Key, methodName switch
            {
                "Alloc" => RuntimeIntrinsic.NativeMemoryAlloc,
                "Realloc" => RuntimeIntrinsic.NativeMemoryRealloc,
                "AlignedAllocCore" => RuntimeIntrinsic.NativeMemoryAlignedAlloc,
                _ => RuntimeIntrinsic.NativeMemoryAlignedRealloc,
            })), new VectorCallClassifier());

        var requirement = Assert.Single(discovery.Discover(new CilInstruction(
            0,
            1,
            CilOperation.Call,
            new CilOperand.Entity(method.Key))));

        Assert.Equal(ManagedExceptionKind.OutOfMemory, requirement.Kind);
    }

    [Fact]
    public void UnsafeUnboxRequiresNullReferenceAndInvalidCastExceptions()
    {
        var method = new MethodDefinitionModel(
            new EntityKey(Assembly, 22),
            new EntityKey(Assembly, 23),
            "Unbox",
            true,
            MethodSignatureModel.Create(
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedReference),
            1);
        var discovery = new ImplicitExceptionDiscovery(
            new SingleMethodRepository(method),
            new UnsafeSymbolFormatter(),
            RuntimeExceptions((method.Key, RuntimeIntrinsic.UnsafeUnbox)), new VectorCallClassifier());

        var requirements = discovery.Discover(new CilInstruction(
            0,
            1,
            CilOperation.Call,
            new CilOperand.MethodInstance(new MethodInstanceModel(
                method,
                CliTypeIdentity.Named(
                    Assembly,
                    "System.Runtime.CompilerServices",
                    "Unsafe",
                    false),
                [CliTypeIdentity.FromStackKind(CliValueKind.I4)],
                method.Signature))));

        Assert.Equal(
            [ManagedExceptionKind.NullReference, ManagedExceptionKind.InvalidCast],
            requirements.Select(requirement => requirement.Kind));
    }

    // Only a reference store is checked against the array's element type: a stelem of a value type never throws
    // ArrayTypeMismatchException, while one of a reference type or of a type not known to be a value type may.
    [Theory]
    [InlineData("i4", true, false)]
    [InlineData("string", false, true)]
    public void OnlyReferenceElementStoresNeedACovarianceCheck(string element, bool valueType, bool checks)
    {
        var instruction = new CilInstruction(0, 1, CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(
            CliTypeIdentity.Primitive(element, valueType ? CliValueKind.I4 : CliValueKind.ManagedReference, valueType)));

        var discovered = new ImplicitExceptionDiscovery(new UnusedMethodRepository(), new UnusedSymbolFormatter(), RuntimeExceptions(), new VectorCallClassifier())
            .Discover(instruction);

        Assert.Equal(checks, discovered.Any(static requirement => requirement.Kind == ManagedExceptionKind.ArrayTypeMismatch));
    }

    // A store the body's array store proof finds exact cannot throw ArrayTypeMismatchException; a proof of another
    // snapshot of the body says nothing.
    [Theory]
    [InlineData(CilOperation.StoreArrayElementReference, true, false, false)]
    [InlineData(CilOperation.StoreArrayElementReference, false, false, true)]
    [InlineData(CilOperation.StoreArrayElementReference, true, true, true)]
    [InlineData(CilOperation.StoreArrayElement, true, false, false)]
    [InlineData(CilOperation.StoreArrayElement, false, false, true)]
    public void StoresTheArrayStoreProofFindsExactNeedNoCovarianceCheck(CilOperation operation, bool exact, bool otherSnapshot,
        bool checks)
    {
        var store = new CilInstruction(3, 4, operation, operation == CilOperation.StoreArrayElement
            ? new CilOperand.TypeIdentity(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false))
            : new CilOperand.None());
        ImmutableArray<CilInstruction> instructions =
        [
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(2, 3, CilOperation.LoadNull, new CilOperand.None()),
            store,
            new(4, 5, CilOperation.Return, new CilOperand.None()),
        ];
        var body = BodyOf(instructions) with
        {
            ArrayStoreProof = new ArrayStoreProof(otherSnapshot ? [.. instructions] : instructions, exact ? [3] : []),
        };

        var discovered = new ImplicitExceptionDiscovery(new UnusedMethodRepository(), new UnusedSymbolFormatter(), RuntimeExceptions(), new VectorCallClassifier())
            .Discover(body, store);

        Assert.Equal([ManagedExceptionKind.NullReference, ManagedExceptionKind.IndexOutOfRange,
            .. checks ? [ManagedExceptionKind.ArrayTypeMismatch] : Array.Empty<ManagedExceptionKind>()],
            discovered.Select(static requirement => requirement.Kind));
    }

    // A check the body's integer proof rules out is emitted without its throw, so the instruction requires nothing for it;
    // a proof of another snapshot of the body says nothing.
    [Theory]
    [InlineData(false, false, false, new[] { ManagedExceptionKind.DivideByZero, ManagedExceptionKind.Overflow })]
    [InlineData(true, false, false, new[] { ManagedExceptionKind.Overflow })]
    [InlineData(false, true, false, new[] { ManagedExceptionKind.DivideByZero })]
    [InlineData(true, true, false, new ManagedExceptionKind[0])]
    [InlineData(true, true, true, new[] { ManagedExceptionKind.DivideByZero, ManagedExceptionKind.Overflow })]
    public void ChecksTheIntegerProofRulesOutRequireNothing(bool nonZero, bool noOverflow, bool otherSnapshot, ManagedExceptionKind[] expected)
    {
        var divRem = new MethodDefinitionModel(new EntityKey(Assembly, 7), new EntityKey(Assembly, 0x02000001), "DivRem", true,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.ValueType),
                [CliTypeIdentity.FromStackKind(CliValueKind.I4), CliTypeIdentity.FromStackKind(CliValueKind.I4)]), 0);
        foreach (var check in new[]
        {
            new CilInstruction(2, 3, CilOperation.Divide, new CilOperand.None()),
            new CilInstruction(2, 3, CilOperation.Call, new CilOperand.MethodInstance(new MethodInstanceModel(divRem,
                CliTypeIdentity.Named(Assembly, "System", "Math", false), [], divRem.Signature))),
        })
        {
            ImmutableArray<CilInstruction> instructions =
            [
                new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
                new(1, 2, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
                check,
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ];
            var proof = new IntegerCheckProof(otherSnapshot ? [.. instructions] : instructions,
                nonZero ? [2] : [], noOverflow ? [2] : []);
            var body = BodyOf(instructions) with { IntegerCheckProof = proof };

            var discovered = new ImplicitExceptionDiscovery(new UnusedMethodRepository(), new UnusedSymbolFormatter(),
                RuntimeExceptions((divRem.Key, RuntimeIntrinsic.IntegerDivRem)), new VectorCallClassifier()).Discover(body, check);

            Assert.Equal(expected, discovered.Select(static requirement => requirement.Kind));
        }
    }

    [Fact]
    public void RejectsAMissingBodyOrInstruction()
    {
        var discovery = new ImplicitExceptionDiscovery(new UnusedMethodRepository(), new UnusedSymbolFormatter(), RuntimeExceptions(), new VectorCallClassifier());
        var instruction = new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None());

        Assert.Throws<ArgumentNullException>(() => discovery.Discover(null!, instruction));
        Assert.Throws<ArgumentNullException>(() => discovery.Discover(BodyOf([instruction]), null!));
    }

    // A body holding only the instruction, for discovery that reads no proof.
    internal static CilMethodBody BodyOf(ImmutableArray<CilInstruction> instructions) =>
        new(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000099), new EntityKey(Assembly, 0x02000099), "Probe", true,
            MethodSignatureModel.Create(CliValueKind.Void), 0), 8, [], instructions);

    // Vector128.Create(Vector128<T>) by its definition or as an instance: only a T that vectors do not support throws.
    [Theory]
    [InlineData("i4", false, false)]
    [InlineData("i4", true, false)]
    [InlineData("char", false, true)]
    [InlineData("char", true, true)]
    public void AVectorCallThrowsForAnUnsupportedElementType(string element, bool instance, bool throws)
    {
        var vector = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System.Runtime.Intrinsics", "Vector128`1", isValueType: true),
            [CliTypeIdentity.Primitive(element, CliValueKind.I4)]);
        var method = new MethodDefinitionModel(new EntityKey(Assembly, 7), new EntityKey(Assembly, 1), "Negate", true, new MethodSignatureModel(vector, [vector]), 0);
        var discovery = new ImplicitExceptionDiscovery(new SingleMethodRepository(method), new StringSymbolFormatter(),
            RuntimeExceptions((method.Key, RuntimeIntrinsic.SimdNegate)), new VectorCallClassifier());
        CilOperand operand = instance
            ? new CilOperand.MethodInstance(new MethodInstanceModel(method, vector, [], method.Signature))
            : new CilOperand.Entity(method.Key);

        ManagedExceptionKind[] expected = throws ? [ManagedExceptionKind.NotSupported] : [];
        Assert.Equal(expected, discovery.Discover(new(0, 1, CilOperation.Call, operand)).Select(static requirement => requirement.Kind));
    }

    private static ImmutableArray<ReachabilityExceptionRequirement> Discover(
        CilInstruction instruction) =>
        new ImplicitExceptionDiscovery(
            new ConfigurableMethodRepository(),
            new StringSymbolFormatter(),
            RuntimeExceptions(
                (new EntityKey(Assembly, 3), RuntimeIntrinsic.StringCharacterAt),
                (new EntityKey(Assembly, 4), RuntimeIntrinsic.StringLength)), new VectorCallClassifier())
            .Discover(instruction);

    private static RuntimeIntrinsicExceptionRequirementProvider RuntimeExceptions(
        params (EntityKey Method, RuntimeIntrinsic Intrinsic)[] entries) =>
        new RuntimeIntrinsicExceptionRequirementProvider(
            new FixedRuntimeIntrinsicRegistry(entries));

    private static readonly AssemblyIdentity Assembly = new("in-memory");

    private sealed class ConfigurableMethodRepository : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key.MetadataToken switch
        {
            2 => new MethodDefinitionModel(
                key,
                new EntityKey(Assembly, 1),
                ".ctor",
                false,
                MethodSignatureModel.Create(
                    CliValueKind.Void,
                    CliValueKind.I4,
                    CliValueKind.I4),
                0),
            3 => new MethodDefinitionModel(
                key,
                new EntityKey(Assembly, 4),
                "get_Chars",
                true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4),
                0),
            4 => new MethodDefinitionModel(
                key,
                new EntityKey(Assembly, 4),
                "get_Length",
                true,
                MethodSignatureModel.Create(CliValueKind.I4),
                0),
            _ => new MethodDefinitionModel(
                key,
                new EntityKey(Assembly, 4),
                "Run",
                true,
                MethodSignatureModel.Create(CliValueKind.Void),
                0),
        };
    }

    private sealed class StringSymbolFormatter : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.MetadataToken switch
        {
            1 or 4 => "System.String",
            _ => "Tests.Fixture",
        };

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    private sealed class UnusedMethodRepository : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            throw new InvalidOperationException();
    }

    private sealed class SingleMethodRepository(MethodDefinitionModel method) :
        IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => method;
    }

    private sealed class FixedRuntimeIntrinsicRegistry(
        IEnumerable<(EntityKey Method, RuntimeIntrinsic Intrinsic)> entries) :
        IRuntimeIntrinsicRegistry
    {
        private readonly Dictionary<EntityKey, RuntimeIntrinsic> _entries =
            entries.ToDictionary(entry => entry.Method, entry => entry.Intrinsic);

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic) =>
            _entries.TryGetValue(method, out intrinsic);
    }

    private sealed class NativeMemorySymbolFormatter : ISymbolFormatter
    {
        public string Format(EntityKey key) =>
            "System.Runtime.InteropServices.NativeMemory";

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    private sealed class UnsafeSymbolFormatter : ISymbolFormatter
    {
        public string Format(EntityKey key) =>
            "System.Runtime.CompilerServices.Unsafe";

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    private sealed class UnusedSymbolFormatter : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new InvalidOperationException();

        public string Format(MethodDefinitionModel method) =>
            throw new InvalidOperationException();
    }

    private sealed class FixedTypeSymbolFormatter(string name) : ISymbolFormatter
    {
        public string Format(EntityKey key) => name;
        public string Format(MethodDefinitionModel method) => method.Name;
    }
}

internal static class ImplicitExceptionDiscoveryTestExtensions
{
    // Discovery of an instruction in a body that holds only it.
    public static ImmutableArray<ReachabilityExceptionRequirement> Discover(this ImplicitExceptionDiscovery discovery, CilInstruction instruction) =>
        discovery.Discover(ImplicitExceptionDiscoveryTests.BodyOf([instruction]), instruction);
}
