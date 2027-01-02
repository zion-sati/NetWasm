// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Loops;

// A method a vectorized loop calls: the type that declares it, its name, which
// overload it is and how a lane or element type instantiates it.
internal abstract record VectorLoopMethod(string Type, string Name)
{
    public static VectorLoopMethod ArrayData { get; } = new GenericMethod(
        "System.Runtime.InteropServices.MemoryMarshal", "GetArrayDataReference", 1);

    // Vector128.LoadUnsafe<T>(ref readonly T, nuint) and
    // StoreUnsafe<T>(Vector128<T>, ref T, nuint).
    public static VectorLoopMethod Load { get; } = new GenericMethod("System.Runtime.Intrinsics.Vector128", "LoadUnsafe", 2);

    // NonZeroAddress.Of<T>(ref T): the mark loop versioning puts on an address its test covered.
    public static VectorLoopMethod NonZeroAddress { get; } =
        new GenericMethod("System.Runtime.CompilerServices.NonZeroAddress", "Of", 1);

    // InBoundsIndex.Of<T>(int, T[]): the mark loop versioning puts on an element access's index its test covered.
    public static VectorLoopMethod InBoundsIndex { get; } =
        new GenericMethod("System.Runtime.CompilerServices.InBoundsIndex", "Of", 2);

    public static VectorLoopMethod Store { get; } = new GenericMethod("System.Runtime.Intrinsics.Vector128", "StoreUnsafe", 3);

    // Unsafe.Add<T>(ref T, int): the reference elements on.
    public static VectorLoopMethod UnsafeAddInt32 { get; } = new UnsafeAddInt32Method();

    // Vector128.Sum<T>(Vector128<T>), the lanes' wrapping sum, and
    // GetElement<T>(Vector128<T>, int), one lane.
    public static VectorLoopMethod Sum { get; } = new GenericMethod("System.Runtime.Intrinsics.Vector128", "Sum", 1);

    public static VectorLoopMethod GetElement { get; } = new GenericMethod("System.Runtime.Intrinsics.Vector128", "GetElement", 2);

    // A generic Vector128 method of two vectors: Equals<T>, for instance, whose lanes are a mask, EqualsAny<T> and
    // EqualsAll<T>, which test that mask's lanes, or Max<T>.
    public static VectorLoopMethod Binary(string name) => new GenericMethod("System.Runtime.Intrinsics.Vector128", name, 2);

    // Vector128.WidenLower(Vector128<int>) or WidenUpper: two of the lanes, sign extended to 64 bits.
    public static VectorLoopMethod WidenInt32(string name) => new WidenInt32Method(name);

    // Vector128.WithElement<T>(Vector128<T>, int, T): the vector with one lane replaced.
    public static VectorLoopMethod WithElement { get; } = new GenericMethod("System.Runtime.Intrinsics.Vector128", "WithElement", 3);

    // Vector128's view of a System.Numerics vector, the 16 bytes a Vector4 or Quaternion fills and the lanes a Vector2
    // or Vector3 fills with the rest undefined (AsVector128Unsafe), and the vector back from such a view.
    public static VectorLoopMethod ToVector128(string numerics) => new NumericsBridgeMethod(
        numerics is "System.Numerics.Vector2" or "System.Numerics.Vector3" ? "AsVector128Unsafe" : "AsVector128",
        numerics, ToVector: true);

    public static VectorLoopMethod FromVector128(string numerics) =>
        new NumericsBridgeMethod("As" + numerics[(numerics.LastIndexOf('.') + 1)..], numerics, ToVector: false);

    // Vector128.Create<T>(T): every lane the value.
    public static VectorLoopMethod Broadcast { get; } = new BroadcastMethod();

    // Vector128.Create(int, int, int, int): lanes 0, 1, 2 and 3 from the
    // arguments, whatever the lane type.
    public static VectorLoopMethod CreateInt32 { get; } = new CreateInt32Method();

    public abstract bool Matches(MethodDefinitionModel method);

    public abstract CliGenericContext Context(CliTypeIdentity lane);

    // A generic method with Parameters parameters, instantiated for the lane.
    private sealed record GenericMethod(string Type, string Name, int Parameters) : VectorLoopMethod(Type, Name)
    {
        public override bool Matches(MethodDefinitionModel method) =>
            method.GenericArity == 1 && method.Signature.ParameterSignatureTypes.Length == Parameters;

        public override CliGenericContext Context(CliTypeIdentity lane) => new([], [lane]);
    }

    private sealed record BroadcastMethod() : VectorLoopMethod("System.Runtime.Intrinsics.Vector128", "Create")
    {
        public override bool Matches(MethodDefinitionModel method) =>
            method.GenericArity == 1 &&
            method.Signature.ParameterSignatureTypes is [{ Shape: CliTypeShape.GenericMethodParameter }];

        public override CliGenericContext Context(CliTypeIdentity lane) => new([], [lane]);
    }

    // A non-generic Vector128 extension that views Numerics as Vector128<float> (ToVector) or the reverse.
    private sealed record NumericsBridgeMethod(string Bridge, string Numerics, bool ToVector)
        : VectorLoopMethod("System.Runtime.Intrinsics.Vector128", Bridge)
    {
        public override bool Matches(MethodDefinitionModel method) =>
            method.GenericArity == 0 &&
            method.Signature.ParameterSignatureTypes is [var source] &&
            (ToVector ? source : method.Signature.ReturnSignatureType).FullName == Numerics;

        public override CliGenericContext Context(CliTypeIdentity lane) => new([], []);
    }

    private sealed record UnsafeAddInt32Method() : VectorLoopMethod("System.Runtime.CompilerServices.Unsafe", "Add")
    {
        public override bool Matches(MethodDefinitionModel method) =>
            method.GenericArity == 1 &&
            method.Signature.ParameterSignatureTypes is [{ Shape: CliTypeShape.ManagedByReference }, { CanonicalName: "primitive:i4" }];

        public override CliGenericContext Context(CliTypeIdentity lane) => new([], [lane]);
    }

    private sealed record WidenInt32Method(string Half) : VectorLoopMethod("System.Runtime.Intrinsics.Vector128", Half)
    {
        public override bool Matches(MethodDefinitionModel method) =>
            method.GenericArity == 0 &&
            method.Signature.ParameterSignatureTypes is [var vector] &&
            vector.TypeArguments is [var lane] &&
            lane.CanonicalName == "primitive:i4";

        public override CliGenericContext Context(CliTypeIdentity lane) => new([], []);
    }

    private sealed record CreateInt32Method() : VectorLoopMethod("System.Runtime.Intrinsics.Vector128", "Create")
    {
        public override bool Matches(MethodDefinitionModel method) =>
            method.GenericArity == 0 &&
            method.Signature.ParameterSignatureTypes is { Length: 4 } parameters &&
            parameters.All(static parameter => parameter.CanonicalName == "primitive:i4");

        public override CliGenericContext Context(CliTypeIdentity lane) => new([], []);
    }
}

// A Vector128<T> operator by name, op_Addition or op_LeftShift for instance:
// binary operators take two vectors and shifts a vector and an int.
internal sealed record VectorLoopOperator(string Name) : VectorLoopMethod("System.Runtime.Intrinsics.Vector128`1", Name)
{
    public override bool Matches(MethodDefinitionModel method) =>
        method.IsStatic &&
        (Name is "op_UnaryNegation" or "op_OnesComplement"
            ? method.Signature.ParameterSignatureTypes.Length == 1
            : Name is "op_LeftShift" or "op_RightShift" or "op_UnsignedRightShift"
                ? method.Signature.ParameterSignatureTypes is [_, { CanonicalName: "primitive:i4" }]
                : method.Signature.ParameterSignatureTypes is [{ Shape: CliTypeShape.GenericInstantiation }, { Shape: CliTypeShape.GenericInstantiation }]);

    public override CliGenericContext Context(CliTypeIdentity lane) => new([lane], []);
}

internal interface IVectorLoopMethodResolver
{
    MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane);
}

internal sealed class VectorLoopMethodResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver instances,
    ISymbolFormatter symbols) : IVectorLoopMethodResolver
{
    private readonly ConcurrentDictionary<(VectorLoopMethod Method, string Lane), MethodInstanceModel> _instances = new();

    public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane) =>
        _instances.GetOrAdd((method, lane.CanonicalName), _ =>
        {
            var definition = types.FindType(method.Type, "a vectorized loop").Methods.Select(methods.GetMethod)
                .ContractMember(candidate => candidate.Name == method.Name && method.Matches(candidate), method.Type,
                    method.Name);
            return instances.ResolveMethodInstance(definition.Key.Assembly, definition.Key.MetadataToken,
                symbols.Format(definition), 0, method.Context(lane));
        });
}
