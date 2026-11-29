// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Core.Tests.NativeInterop;

public sealed class NativeAbiSignaturePlannerTests
{
    // Narrow integers are blittable, as on desktop .NET, and travel as an i32.
    [Theory]
    [InlineData("i1", CliValueKind.I4)]
    [InlineData("u1", CliValueKind.I4)]
    [InlineData("i2", CliValueKind.I4)]
    [InlineData("u2", CliValueKind.I4)]
    [InlineData("i4", CliValueKind.I4)]
    [InlineData("u4", CliValueKind.I4)]
    [InlineData("i8", CliValueKind.I8)]
    [InlineData("u8", CliValueKind.I8)]
    [InlineData("f4", CliValueKind.F4)]
    [InlineData("f8", CliValueKind.F8)]
    [InlineData("nativeint", CliValueKind.NativeInt)]
    [InlineData("nativeuint", CliValueKind.NativeInt)]
    public void BothProfilesPreserveScalarSignatures(string name, CliValueKind kind)
    {
        var type = CliTypeIdentity.Primitive(name, kind);
        foreach (var profile in new[] { NativeAbiSignatureKind.Import, NativeAbiSignatureKind.Callback })
        {
            var result = Planner().Plan(MethodSignatureModel.Create(type, type), profile, "callback");
            Assert.Equal(type, result.PhysicalSignature.ReturnSignatureType);
            Assert.Equal(type, Assert.Single(result.PhysicalSignature.ParameterSignatureTypes));
            Assert.Equal(kind, result.PhysicalSignature.ReturnType);
        }
    }

    // Under disabled runtime marshalling, bool is C's one-byte bool and char is char16_t, each an i32 the sender
    // has extended, in imports, callbacks and a function-pointer parameter's callback signature alike. An assembly
    // that keeps runtime marshalling needs marshalling for both.
    [Theory]
    [InlineData("bool")]
    [InlineData("char")]
    public void BoolAndCharAreScalarsOnlyUnderDisabledRuntimeMarshalling(string name)
    {
        var type = CliTypeIdentity.Primitive(name, CliValueKind.I4);
        foreach (var kind in new[] { NativeAbiSignatureKind.Import, NativeAbiSignatureKind.Callback })
        {
            var signature = MethodSignatureModel.Create(type, type);
            var result = Planner().Plan(signature, kind, "native-call", NativeMarshallingRules.Disabled);
            Assert.Equal(CliValueKind.I4, result.PhysicalSignature.ReturnType);
            Assert.Equal(type, Assert.Single(result.PhysicalSignature.ParameterSignatureTypes));
            Assert.Equal(type, Assert.Single(result.Parameters).Value.LogicalType);
            Reject(signature, kind);
        }
        var callback = CliTypeIdentity.FunctionPointer(new(0x01, 0, 1, MethodSignatureModel.Create(type, type)));
        var import = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), callback);
        Assert.Equal(CliValueKind.NativeInt, Assert.Single(Planner().Plan(import, NativeAbiSignatureKind.Import,
            "native-call", NativeMarshallingRules.Disabled).PhysicalSignature.ParameterTypes));
        Reject(import, NativeAbiSignatureKind.Import);
    }

    [Theory]
    [InlineData(NativeAbiSignatureKind.Import)]
    [InlineData(NativeAbiSignatureKind.Callback)]
    public void VoidAndClosedPointersUseOnePhysicalSignatureAuthority(NativeAbiSignatureKind kind)
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void));
        var result = Planner().Plan(MethodSignatureModel.Create(pointer, pointer), kind, "callback");
        Assert.Equal(CliValueKind.NativeInt, result.PhysicalSignature.ReturnType);
        Assert.Equal(CliValueKind.NativeInt, Assert.Single(result.PhysicalSignature.ParameterTypes));
        Assert.Equal(CliValueKind.Void,
            Planner().Plan(MethodSignatureModel.Create(CliValueKind.Void), kind, "callback").PhysicalSignature.ReturnType);
    }

    [Theory]
    [InlineData("i4", CliValueKind.I4)]
    [InlineData("u4", CliValueKind.I4)]
    [InlineData("i8", CliValueKind.I8)]
    [InlineData("u8", CliValueKind.I8)]
    [InlineData("f4", CliValueKind.F4)]
    [InlineData("f8", CliValueKind.F8)]
    [InlineData("nativeint", CliValueKind.NativeInt)]
    [InlineData("nativeuint", CliValueKind.NativeInt)]
    public void ScalarByrefsBelongOnlyToImportParameters(string name, CliValueKind kind)
    {
        var byref = CliTypeIdentity.ManagedByReference(CliTypeIdentity.Primitive(name, kind));
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), byref);
        Assert.Equal(CliValueKind.NativeInt,
            Assert.Single(Planner().Plan(signature, NativeAbiSignatureKind.Import, "import").PhysicalSignature.ParameterTypes));
        Reject(signature, NativeAbiSignatureKind.Callback);
        Reject(MethodSignatureModel.Create(byref), NativeAbiSignatureKind.Import);
        Reject(MethodSignatureModel.Create(byref), NativeAbiSignatureKind.Callback);
        // Desktop .NET rejects ref, in and out under disabled runtime marshalling.
        var disabled = Assert.Throws<CompilerException>(() => Planner().Plan(
            signature, NativeAbiSignatureKind.Import, "import", NativeMarshallingRules.Disabled));
        Assert.Equal(DiagnosticCode.NativeInterop, disabled.Diagnostic.Code);
    }

    // Each unmanaged pointer desktop .NET 11 calls with its C convention: a C, StdCall or ThisCall
    // header, or Unmanaged with optional CallConv modifiers. A header's own modifiers, and required
    // ones ("!"), name no convention.
    [Theory]
    [InlineData(0x01)]
    [InlineData(0x01, "CallConvFastcall")]
    [InlineData(0x02)]
    [InlineData(0x03)]
    [InlineData(0x09)]
    [InlineData(0x09, "CallConvCdecl")]
    [InlineData(0x09, "CallConvSuppressGCTransition")]
    [InlineData(0x09, "CallConvStdcall", "CallConvMemberFunction")]
    [InlineData(0x09, "!CallConvFastcall")]
    public void ClosedFunctionPointersLowerOnlyForImportParameters(
        byte header,
        params string[] modifiers)
    {
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var nativeInteger = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
        var callbackReturn = modifiers.Aggregate(integer, static (type, modifier) =>
            CliTypeIdentity.Modified(type, Convention(modifier.TrimStart('!')), isRequired: modifier[0] == '!'));
        var functionPointer = CliTypeIdentity.FunctionPointer(new(
            header,
            0,
            2,
            MethodSignatureModel.Create(callbackReturn, integer, nativeInteger)));
        var import = MethodSignatureModel.Create(
            CliTypeIdentity.FromStackKind(CliValueKind.Void),
            functionPointer);

        var plan = Planner().Plan(
            import,
            NativeAbiSignatureKind.Import,
            "native-register");

        Assert.Equal(
            CliValueKind.NativeInt,
            Assert.Single(plan.PhysicalSignature.ParameterTypes));
        Assert.Equal(functionPointer, Assert.Single(plan.Parameters).Value.LogicalType);
        Reject(import, NativeAbiSignatureKind.Callback);
        Reject(MethodSignatureModel.Create(functionPointer), NativeAbiSignatureKind.Import);
    }

    [Fact]
    public void FunctionPointerParametersRejectManagedVariableGenericAndUnsupportedConventions()
    {
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var voidType = CliTypeIdentity.FromStackKind(CliValueKind.Void);
        var validSignature = MethodSignatureModel.Create(voidType, integer);
        var invalid = new[]
        {
            CliTypeIdentity.FunctionPointer(new(0x00, 0, 1, validSignature)),
            CliTypeIdentity.FunctionPointer(new(0x04, 0, 1, validSignature)),
            CliTypeIdentity.FunctionPointer(new(0x05, 0, 1, validSignature)),
            CliTypeIdentity.FunctionPointer(new(0x09, 1, 1, validSignature)),
            CliTypeIdentity.FunctionPointer(new(0x09, 0, 0, validSignature)),
            CliTypeIdentity.FunctionPointer(new(
                0x09,
                0,
                1,
                MethodSignatureModel.Create(
                    CliTypeIdentity.Modified(
                        voidType,
                        Convention("CallConvFastcall"),
                        isRequired: false),
                    integer))),
            CliTypeIdentity.FunctionPointer(new(
                0x09,
                0,
                1,
                MethodSignatureModel.Create(
                    CliTypeIdentity.Modified(
                        integer,
                        Convention("CallConvSwift"),
                        isRequired: false),
                    integer))),
            CliTypeIdentity.FunctionPointer(new(
                0x09,
                0,
                1,
                MethodSignatureModel.Create(
                    CliTypeIdentity.Modified(
                        CliTypeIdentity.Modified(
                            integer,
                            Convention("CallConvCdecl"),
                            isRequired: false),
                        Convention("CallConvCdecl"),
                        isRequired: false),
                    integer))),
            CliTypeIdentity.FunctionPointer(new(
                0x09,
                0,
                1,
                MethodSignatureModel.Create(
                    voidType,
                    CliTypeIdentity.GenericParameter(method: false, 0)))),
        };

        foreach (var functionPointer in invalid)
        {
            Reject(
                MethodSignatureModel.Create(voidType, functionPointer),
                NativeAbiSignatureKind.Import);
        }
    }

    [Theory]
    [InlineData(NativeAbiSignatureKind.Import)]
    [InlineData(NativeAbiSignatureKind.Callback)]
    public void UnsupportedShapesRejectWithTheirOriginalMethodIdentity(NativeAbiSignatureKind kind)
    {
        var assembly = new AssemblyIdentity("NativeFixture");
        var aggregate = CliTypeIdentity.Named(assembly, "Fixture", "Pair", true);
        var reference = CliTypeIdentity.Named(assembly, "Fixture", "Node", false);
        var scalar = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        foreach (var type in new[]
        {
            CliTypeIdentity.Primitive("bool", CliValueKind.I4),
            CliTypeIdentity.Primitive("char", CliValueKind.I4),
            CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false),
            CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false),
            aggregate,
            reference,
            CliTypeIdentity.SzArray(scalar),
            CliTypeIdentity.Array(scalar, 2),
            CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.GenericParameter(false, 0)),
            CliTypeIdentity.Modified(scalar, reference, false),
        })
        {
            Reject(MethodSignatureModel.Create(type), kind);
            Reject(MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), type), kind);
            Reject(MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
                CliTypeIdentity.ManagedByReference(type)), kind);
        }
        Reject(MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            CliTypeIdentity.FromStackKind(CliValueKind.Void)), kind);
        Reject(MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            CliTypeIdentity.ManagedByReference(CliTypeIdentity.FromStackKind(CliValueKind.Void))), kind);
        // A by-reference pointer is an import parameter only.
        if (kind == NativeAbiSignatureKind.Callback)
        {
            Reject(MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
                CliTypeIdentity.ManagedByReference(CliTypeIdentity.UnmanagedPointer(scalar))), kind);
        }
        var functionPointer = CliTypeIdentity.FunctionPointer(new(
            1,
            0,
            0,
            MethodSignatureModel.Create(CliValueKind.Void)));
        Reject(MethodSignatureModel.Create(functionPointer), kind);
        if (kind == NativeAbiSignatureKind.Callback)
        {
            Reject(
                MethodSignatureModel.Create(
                    CliTypeIdentity.FromStackKind(CliValueKind.Void),
                    functionPointer),
                kind);
        }
    }

    [Fact]
    public void RequiredSignatureProfileAndMethodIdentityRejectAtTheBoundary()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!, NativeAbiSignatureKind.Import, "method"));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(signature, NativeAbiSignatureKind.Import, null!));
        Assert.Throws<ArgumentException>(() => Planner().Plan(signature, NativeAbiSignatureKind.Import, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => Planner().Plan(signature, (NativeAbiSignatureKind)2, "method"));
        Assert.Throws<ArgumentNullException>(() => new NativeAbiSignaturePlanner(null!));
    }

    [Fact]
    public void AggregateMappingsPreserveLogicalIndicesWhilePlanningHiddenResultsAndIgnoredOperands()
    {
        var assembly = new AssemblyIdentity("NativeFixture");
        var empty = CliTypeIdentity.Named(assembly, "Fixture", "Empty", true);
        var singleton = CliTypeIdentity.Named(assembly, "Fixture", "Single", true);
        var pair = CliTypeIdentity.Named(assembly, "Fixture", "Pair", true);
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
        var aggregates = new FixedAggregatePlanner(new Dictionary<CliTypeIdentity, NativeAbiValuePlan>
        {
            [empty] = new(NativeAbiValueKind.IgnoredAggregate, empty, null, 1, 1),
            [singleton] = new(NativeAbiValueKind.ScalarizedAggregate, singleton, integer, 4, 4, integer),
            [pair] = new(NativeAbiValueKind.IndirectAggregate, pair, pointer, 16, 8),
        });
        var planner = Assert.IsAssignableFrom<INativeAbiSignaturePlanner>(new NativeAbiSignaturePlanner(aggregates));
        var logical = MethodSignatureModel.Create(pair, empty, singleton,
            CliTypeIdentity.FromStackKind(CliValueKind.I8), pair);

        var plan = planner.Plan(logical, NativeAbiSignatureKind.Import, "native-call");

        Assert.Same(logical, plan.LogicalSignature);
        Assert.Equal(CliValueKind.Void, plan.PhysicalSignature.ReturnType);
        Assert.Equal([CliValueKind.NativeInt, CliValueKind.I4, CliValueKind.I8, CliValueKind.NativeInt],
            plan.PhysicalSignature.ParameterTypes.ToArray());
        Assert.Equal(0, plan.HiddenResultParameterIndex);
        Assert.Equal([0, 1, 2, 3], plan.Parameters.Select(parameter => parameter.LogicalIndex));
        Assert.Equal(new int?[] { null, 1, 2, 3 }, plan.Parameters.Select(parameter => parameter.PhysicalIndex));
        Assert.Equal(aggregates.Values[pair], plan.Result);
        Assert.Equal([pair, empty, singleton, pair], aggregates.Calls);
        Assert.Equal(aggregates.Values[empty], plan.Parameters[0].Value);
        Assert.Equal(aggregates.Values[singleton], plan.Parameters[1].Value);
        Assert.Equal(aggregates.Values[pair], plan.Parameters[3].Value);
        aggregates.Calls.Clear();

        var direct = planner.Plan(MethodSignatureModel.Create(singleton), NativeAbiSignatureKind.Import, "native-call");
        Assert.Equal(CliValueKind.I4, direct.PhysicalSignature.ReturnType);
        Assert.Empty(direct.PhysicalSignature.ParameterTypes);
        Assert.Null(direct.HiddenResultParameterIndex);
        var ignored = planner.Plan(MethodSignatureModel.Create(empty), NativeAbiSignatureKind.Import, "native-call");
        Assert.Equal(CliValueKind.Void, ignored.PhysicalSignature.ReturnType);
        Assert.Empty(ignored.PhysicalSignature.ParameterTypes);
        Assert.Null(ignored.HiddenResultParameterIndex);
        // A callback the C ABI calls takes and returns structs as an import passes them.
        var callback = planner.Plan(logical, NativeAbiSignatureKind.Callback, "native-call");
        Assert.Equal(plan.PhysicalSignature.ReturnType, callback.PhysicalSignature.ReturnType);
        Assert.Equal(plan.PhysicalSignature.ParameterTypes, callback.PhysicalSignature.ParameterTypes);
        Assert.Equal(plan.HiddenResultParameterIndex, callback.HiddenResultParameterIndex);
    }

    // Desktop .NET's runtime marshalling pins any blittable value passed by reference: a pointer, an unmanaged function
    // pointer and a struct the C ABI lays out, as well as a scalar. Only an import parameter takes one, and disabled
    // runtime marshalling none; a struct the aggregate planner rejects stays rejected.
    [Fact]
    public void ImportsPinPointersFunctionPointersAndQualifiedStructsByReference()
    {
        var assembly = new AssemblyIdentity("NativeFixture");
        var pair = CliTypeIdentity.Named(assembly, "Fixture", "Pair", true);
        var aggregates = new FixedAggregatePlanner(new Dictionary<CliTypeIdentity, NativeAbiValuePlan>
        {
            [pair] = new(NativeAbiValueKind.IndirectAggregate, pair, CliTypeIdentity.FromStackKind(CliValueKind.NativeInt), 16, 8),
        });
        var planner = new NativeAbiSignaturePlanner(aggregates);
        var functionPointer = CliTypeIdentity.FunctionPointer(new(0x09, 0, 1, MethodSignatureModel.Create(
            CliTypeIdentity.FromStackKind(CliValueKind.I4), CliTypeIdentity.FromStackKind(CliValueKind.I4))));
        foreach (var element in new[]
        {
            CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.Primitive("u1", CliValueKind.I4)),
            CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.UnmanagedPointer(pair)),
            functionPointer,
            pair,
        })
        {
            var byReference = CliTypeIdentity.ManagedByReference(element);
            var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.I4), byReference);
            var plan = planner.Plan(signature, NativeAbiSignatureKind.Import, "native-call");
            Assert.Equal(CliValueKind.NativeInt, Assert.Single(plan.PhysicalSignature.ParameterTypes));
            Assert.Equal(NativeAbiValueKind.Scalar, Assert.Single(plan.Parameters).Value.Kind);
            RejectWith(planner, signature, NativeAbiSignatureKind.Callback);
            RejectWith(planner, MethodSignatureModel.Create(byReference), NativeAbiSignatureKind.Import);
            var disabled = Assert.Throws<CompilerException>(() => planner.Plan(
                signature, NativeAbiSignatureKind.Import, "native-call", NativeMarshallingRules.Disabled));
            Assert.Equal(DiagnosticCode.NativeInterop, disabled.Diagnostic.Code);
        }
        Assert.Contains(pair, aggregates.Calls);
        Reject(MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            CliTypeIdentity.ManagedByReference(pair)), NativeAbiSignatureKind.Import);
    }

    private sealed class FixedAggregatePlanner(Dictionary<CliTypeIdentity, NativeAbiValuePlan> values) : INativeAggregateAbiPlanner
    {
        public Dictionary<CliTypeIdentity, NativeAbiValuePlan> Values { get; } = values;
        public List<CliTypeIdentity> Calls { get; } = [];

        public NativeAbiValuePlan Plan(CliTypeIdentity type, string methodName, NativeMarshallingRules rules)
        {
            Assert.Equal("native-call", methodName);
            Calls.Add(type);
            return Values[type];
        }
    }

    private static void RejectWith(NativeAbiSignaturePlanner planner, MethodSignatureModel signature, NativeAbiSignatureKind kind)
    {
        var error = Assert.Throws<CompilerException>(() => planner.Plan(signature, kind, "native-call"));
        Assert.Equal(DiagnosticCode.NativeInterop, error.Diagnostic.Code);
        Assert.Equal("native-call", error.Diagnostic.Method);
    }

    private static INativeAbiSignaturePlanner Planner() =>
        Assert.IsAssignableFrom<INativeAbiSignaturePlanner>(NativeAbiTestSupport.ScalarSignatures());

    private static CliTypeIdentity Convention(string name) =>
        CliTypeIdentity.Named(
            new AssemblyIdentity("System.Private.CoreLib"),
            "System.Runtime.CompilerServices",
            name,
            isValueType: false);

    private static void Reject(MethodSignatureModel signature, NativeAbiSignatureKind kind)
    {
        var error = Assert.Throws<CompilerException>(() => Planner().Plan(signature, kind, "qualified-method"));
        Assert.Equal(DiagnosticCode.NativeInterop, error.Diagnostic.Code);
        Assert.Equal("qualified-method", error.Diagnostic.Method);
    }
}
