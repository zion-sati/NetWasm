// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class TypeTestInstructionEmitterTests
{
    [Fact]
    public void CastClassEmitsManagedInvalidCastPath()
    {
        var request = CreateRequest(CilOperation.CastClass);

        Emit(AsProvider(CreateEmitter()), request);

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request));
        Assert.True(ContainsManagedThrow(GetCodeBytes(request)));
    }

    [Fact]
    public void IsInstanceWritesNullOnFailureWithoutThrowing()
    {
        var request = CreateRequest(CilOperation.IsInstance);

        Emit(AsProvider(CreateEmitter()), request);

        Assert.Equal([CliValueKind.ManagedReference], request.Stack);
        Assert.False(ContainsManagedThrow(GetCodeBytes(request)));
    }

    [Fact]
    public void RuntimeTypeOperandUsesResolvedTypeIdentity()
    {
        var request = CreateRequest(
            CilOperation.CastClass,
            new CilOperand.TypeIdentity(ValueType()));

        AsTypeTest(CreateEmitter()).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: false);

        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request));
    }

    [Fact]
    public void KnownCallerWithoutPlannedSiteFallsBackToRuntimeTest()
    {
        var caller = CreateCaller();
        var request = WithCaller(
            CreateRequest(
                CilOperation.CastClass,
                new CilOperand.TypeIdentity(ValueType())),
            caller);

        AsTypeTest(CreateEmitter()).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: false);

        Assert.Contains(WasmOpcodes.Call, GetCodeBytes(request));
        Assert.True(ContainsManagedThrow(GetCodeBytes(request)));
    }

    [Fact]
    public void NullableFallbackTestsTheBoxedUnderlyingTypeId()
    {
        var layouts = new RecordingLayoutProvider();
        var emitter = new TypeTestInstructionEmitter(
            layouts,
            new AddressInstructionEmitter(layouts),
            layouts,
            CreateTypeOperands(new FakeProgram()),
            WasmRuntimeImports.CreateCatalog(),
            new ImplicitExceptionEmitter(layouts),
            new NullableTypeResolver());
        var underlying = ValueType();
        var nullable = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "System", "Nullable`1", isValueType: true),
            [underlying]);
        var request = WithCaller(
            CreateRequest(
                CilOperation.IsInstance,
                new CilOperand.TypeIdentity(nullable)),
            CreateCaller());

        AsTypeTest(emitter).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        Assert.Equal(underlying, layouts.ObjectIdentityRequest);
    }

    [Fact]
    public void PlannedSiteWithNoMatchingTypesThrowsOnFailure()
    {
        var caller = CreateCaller();
        var request = WithSite(
            CreateRequest(CilOperation.CastClass),
            caller,
            []);

        AsTypeTest(CreateEmitter()).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: false);

        Assert.True(ContainsManagedThrow(GetCodeBytes(request)));
    }

    // An isinst no allocated type passes clears the value outright: nothing to read, nothing to throw.
    [Fact]
    public void PlannedIsInstanceWithNoMatchingTypesClearsTheValue()
    {
        var caller = CreateCaller();
        var request = WithSite(
            CreateRequest(CilOperation.IsInstance),
            caller,
            []);

        AsTypeTest(CreateEmitter()).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        var code = GetCodeBytes(request);
        Assert.DoesNotContain(WasmOpcodes.I32Load, code);
        Assert.Contains(WasmOpcodes.LocalSet, code);
        Assert.False(ContainsManagedThrow(code));
    }

    [Fact]
    public void PlannedSiteReturnsNullForOneMatchingType()
    {
        var caller = CreateCaller();
        var request = WithSite(
            CreateRequest(CilOperation.IsInstance),
            caller,
            [ValueType()]);

        AsTypeTest(CreateEmitter()).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        Assert.Contains(WasmOpcodes.I32Constant, GetCodeBytes(request));
        Assert.False(ContainsManagedThrow(GetCodeBytes(request)));
    }

    [Fact]
    public void PlannedSiteCombinesMultipleMatchingTypes()
    {
        var caller = CreateCaller();
        var request = WithSite(
            CreateRequest(CilOperation.CastClass),
            caller,
            [ValueType(), ReferenceType()], new IdentifiedTypes(new() { [ValueType()] = 5, [ReferenceType()] = 7 }));

        AsTypeTest(CreateEmitter(new IdentifiedTypes(new() { [ValueType()] = 5, [ReferenceType()] = 7 }))).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: false);

        Assert.Contains(WasmOpcodes.I32Or, GetCodeBytes(request));
        Assert.True(ContainsManagedThrow(GetCodeBytes(request)));
    }

    // isinst whose test calls nothing reads the type id from null as from an object, so it has no branch on null:
    // its one if is the failure's. castclass keeps the branch, as null passes it without a throw.
    [Fact]
    public void PlannedIsInstanceHasNoBranch()
    {
        var request = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(), [ValueType()]);
        var code = (RecordingInstructionWriter)GetCodeWriter(request);

        AsTypeTest(CreateEmitter()).Test(request, GetCodeWriter(request), returnNullOnFailure: true);

        var opcodes = code.ToInstructions().Select(instruction => instruction.Opcode).ToArray();
        Assert.DoesNotContain(WasmOpcodes.If, opcodes);
        Assert.Equal([WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.LocalSet], opcodes[..3]);
        Assert.Equal([WasmOpcodes.Select, WasmOpcodes.LocalSet], opcodes[^2..]);
        Assert.False(ContainsManagedThrow(code.ToInstructions()));
    }

    // The checked mode stops at an access of address 0, so there the type id is read only behind the test for null.
    [Fact]
    public void PlannedIsInstanceKeepsItsBranchOnNullWhenAccessesAreChecked()
    {
        var sited = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(), [ValueType()]);
        var request = sited with
        {
            Target = sited.Target with
            {
                RuntimeImportSelection = sited.Target.RuntimeImportSelection with { IncludeCheckedAccess = true },
            },
        };
        var code = new RecordingInstructionWriter();
        RegisterInstructionWriter(request, code);

        AsTypeTest(CreateEmitter()).Test(request, GetCodeWriter(request), returnNullOnFailure: true);

        var opcodes = code.ToInstructions().Select(instruction => instruction.Opcode).ToArray();
        Assert.True(Array.IndexOf(opcodes, WasmOpcodes.If) is var guard && guard >= 0 && guard < Array.IndexOf(opcodes, WasmOpcodes.I32Load));
        Assert.DoesNotContain(WasmOpcodes.Select, opcodes);
        Assert.False(ContainsManagedThrow(code.ToInstructions()));
    }

    [Fact]
    public void PlannedCastClassKeepsItsBranchOnNull()
    {
        var request = WithSite(CreateRequest(CilOperation.CastClass), CreateCaller(), [ValueType()]);
        var code = (RecordingInstructionWriter)GetCodeWriter(request);

        AsTypeTest(CreateEmitter()).Test(request, GetCodeWriter(request), returnNullOnFailure: false);

        Assert.Equal(2, code.ToInstructions().Count(instruction => instruction.Opcode == WasmOpcodes.If));
        Assert.True(ContainsManagedThrow(code.ToInstructions()));
    }

    // Types with consecutive ids are tested together, by one range check.
    [Fact]
    public void ConsecutiveMatchingIdsBecomeOneRangeCheck()
    {
        var types = Types(Enumerable.Range(20, 8));
        var request = WithSite(CreateRequest(CilOperation.CastClass), CreateCaller(), [.. types.Keys], new IdentifiedTypes(types));

        AsTypeTest(CreateEmitter(new IdentifiedTypes(types))).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: false);

        var code = GetCodeBytes(request);
        Assert.Contains(WasmOpcodes.I32LessThanUnsigned, code);
        Assert.DoesNotContain(WasmOpcodes.I32Equal, code);
        Assert.DoesNotContain(WasmOpcodes.I32Or, code);
    }

    // Scattered ids, as an interface's implementations have, are searched by
    // halving instead of compared one by one.
    [Fact]
    public void ScatteredMatchingIdsAreSearched()
    {
        var types = Types(Enumerable.Range(1, 12).Select(index => index * 2));
        var request = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(), [.. types.Keys], new IdentifiedTypes(types));

        AsTypeTest(CreateEmitter(new IdentifiedTypes(types))).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        var code = GetCodeBytes(request).ToArray();
        Assert.Contains(Enumerable.Range(0, code.Length - 1),
            index => code[index] == WasmOpcodes.If && code[index + 1] == 0x7f);
        Assert.Contains(WasmOpcodes.Else, code);
    }

    // A class's allocated subtypes have scattered ids among those of the
    // subtypes it never allocates; the interval of ids the layout compiler
    // numbers for its subtypes covers them all with one range check, and a
    // match outside it, as a covariant array is, keeps its own.
    [Fact]
    public void MatchingIdsInTheTargetsSubtypeIntervalBecomeOneRangeCheck()
    {
        var types = Types([12, 15, 21, 30, 39]);
        types[ValueType()] = 10;
        var request = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(), [.. types.Keys.Where(type => types[type] != 10)], new IdentifiedTypes(types, new() { [ValueType()] = 40 }));

        AsTypeTest(CreateEmitter(new IdentifiedTypes(types, new() { [ValueType()] = 40 }))).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        var code = GetCodeBytes(request).ToArray();
        Assert.Single(code, WasmOpcodes.I32LessThanUnsigned);
        Assert.DoesNotContain(WasmOpcodes.I32Equal, code);
        Assert.DoesNotContain(WasmOpcodes.I32Or, code);
        Assert.DoesNotContain(WasmOpcodes.Else, code);
    }

    [Fact]
    public void MatchesOutsideTheTargetsSubtypeIntervalKeepTheirOwnRuns()
    {
        var types = Types([12, 30, 70]);
        types[ValueType()] = 10;
        var request = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(), [.. types.Keys.Where(type => types[type] != 10)], new IdentifiedTypes(types, new() { [ValueType()] = 40 }));

        AsTypeTest(CreateEmitter(new IdentifiedTypes(types, new() { [ValueType()] = 40 }))).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        var code = GetCodeBytes(request).ToArray();
        Assert.Single(code, WasmOpcodes.I32LessThanUnsigned);
        Assert.Single(code, WasmOpcodes.I32Equal);
        Assert.Single(code, WasmOpcodes.I32Or);
    }

    // A shared array matches where the element in its header does, which the runtime checks, unless the target's
    // subtype interval holds its id; a match below the interval keeps its own run.
    [Fact]
    public void SharedArraysOutsideTheTargetsSubtypeIntervalAreCheckedByTheRuntime()
    {
        var types = Types([5, 12, 30]);
        types[ValueType()] = 10;
        var element = CliTypeIdentity.Named(Assembly, "System", "SharedArrayElement", false);
        var outside = CliTypeIdentity.SzArray(element);
        var inside = CliTypeIdentity.Array(element, 2);
        types[outside] = 50;
        types[inside] = 20;
        var sited = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(),
            [outside, .. types.Keys.Where(type => types[type] is not (10 or 50))], new IdentifiedTypes(types, new() { [ValueType()] = 40 }));
        var request = sited with
        {
            Target = sited.Target with
            {
                RuntimeImportSelection = sited.Target.RuntimeImportSelection with { IncludeSharedArrays = true },
            },
        };
        RegisterInstructionWriter(request, new RecordingInstructionWriter());

        AsTypeTest(CreateEmitter(new IdentifiedTypes(types, new() { [ValueType()] = 40 }))).Test(
            request,
            GetCodeWriter(request),
            returnNullOnFailure: true);

        var code = GetCodeBytes(request).ToArray();
        Assert.Single(code, WasmOpcodes.I32LessThanUnsigned);
        Assert.Equal(2, code.Count(opcode => opcode == WasmOpcodes.I32Equal));
    }

    // The code compares no type id when only shared arrays match.
    [Fact]
    public void ATestThatOnlySharedArraysPassAsksTheRuntimeAlone()
    {
        var types = Types([]);
        types[ValueType()] = 10;
        var array = CliTypeIdentity.SzArray(CliTypeIdentity.Named(Assembly, "System", "SharedArrayElement", false));
        types[array] = 50;
        var layouts = new IdentifiedTypes(types);
        var sited = WithSite(CreateRequest(CilOperation.IsInstance), CreateCaller(), [array], layouts);
        var request = sited with
        {
            Target = sited.Target with
            {
                RuntimeImportSelection = sited.Target.RuntimeImportSelection with { IncludeSharedArrays = true },
            },
        };
        RegisterInstructionWriter(request, new RecordingInstructionWriter());

        AsTypeTest(CreateEmitter(layouts)).Test(request, GetCodeWriter(request), returnNullOnFailure: true);

        var code = GetCodeBytes(request).ToArray();
        Assert.DoesNotContain(WasmOpcodes.I32LessThanUnsigned, code);
        Assert.Single(code, WasmOpcodes.I32Equal);
    }

    private static Dictionary<CliTypeIdentity, int> Types(IEnumerable<int> ids) =>
        ids.ToDictionary(id => CliTypeIdentity.Named(Assembly, "Tests", $"Type{id}", false), id => id);

    // Gives each type its own id, and the types given one the last id of their
    // subtypes, as a linked program does.
    private sealed class IdentifiedTypes(
        Dictionary<CliTypeIdentity, int> ids,
        Dictionary<CliTypeIdentity, int>? lastSubtypeIds = null) : ITypeLayoutProvider
    {
        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => new(ids[type], 16, [])
        {
            LastSubtypeId = Numbers.LastSubtype(lastSubtypeIds?.GetValueOrDefault(type) ?? 0),
        };

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout)
        {
            layout = ids.ContainsKey(type) ? GetObjectLayout(type) : default;
            return ids.ContainsKey(type);
        }

        public ObjectLayout GetObjectLayout(EntityKey type) => throw new NotSupportedException();


        public ProgramNumber StringTypeId => new(ProgramNumberKind.Type, 0);

        public ProgramNumber TypeTypeId => new(ProgramNumberKind.Type, 0);
    }

    private static TypeTestInstructionEmitter CreateEmitter(ITypeLayoutProvider? typeLayouts = null)
    {
        var layouts = new RecordingLayoutProvider();
        return new TypeTestInstructionEmitter(layouts, new AddressInstructionEmitter(layouts), typeLayouts ?? layouts,
            CreateTypeOperands(new FakeProgram()),
            WasmRuntimeImports.CreateCatalog(),
            new ImplicitExceptionEmitter(layouts),
            new NullableTypeResolver());
    }

    private static ITypeTestEmitter AsTypeTest(TypeTestInstructionEmitter emitter) =>
        new[] { emitter }.Cast<ITypeTestEmitter>().Single();

    private static IInstructionCommandProvider AsProvider(
        TypeTestInstructionEmitter emitter) =>
        new[] { emitter }.Cast<IInstructionCommandProvider>().Single();

    private static void Emit(
        IInstructionCommandProvider provider,
        InstructionEmissionRequest request)
    {
        var command = provider.Commands.Single(candidate =>
            candidate.Operation == request.Instruction.Operation);
        command.Emit(
            request,
            GetCodeWriter(request),
            CreateFunctionIndexResolver());
    }

    private static InstructionEmissionRequest CreateRequest(
        CilOperation operation,
        CilOperand? operand = null) => CreateInstructionRequest(
            operation,
            [CliValueKind.ManagedReference],
            operand ?? new CilOperand.Entity(TypeKey));

    private static MethodInstanceModel CreateCaller()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        return new(
            method,
            ReferenceType(),
            [],
            method.Signature);
    }

    private static InstructionEmissionRequest WithCaller(
        InstructionEmissionRequest request,
        MethodInstanceModel caller)
    {
        var updated = request with
        {
            Header = request.Header with { MethodInstance = caller },
        };
        RegisterInstructionWriter(updated, new RecordingInstructionWriter());
        return updated;
    }

    private static InstructionEmissionRequest WithSite(
        InstructionEmissionRequest request,
        MethodInstanceModel caller,
        ImmutableArray<CliTypeIdentity> matchingTypes,
        ITypeLayoutProvider? layouts = null)
    {
        var site = new TypeTestSiteModel(
            caller.CanonicalName,
            request.Instruction.Offset,
            ValueType(),
            matchingTypes);
        var updated = request with
        {
            Header = request.Header with { MethodInstance = caller },
            Target = request.Target with
            {
                TypeTestSites = Lookups.Of(new Dictionary<string, TypeTestSiteModel>
                {
                    [site.Key] = site,
                }),
                TypeTests = new TypeTestRunLookup([site], new TypeTestRunPlanner(layouts ?? new RecordingLayoutProvider(),
                    new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer()))),
            },
        };
        RegisterInstructionWriter(updated, new RecordingInstructionWriter());
        return updated;
    }

    private static CliTypeIdentity ValueType() =>
        CliTypeIdentity.Named(Assembly, "Test", "Value", isValueType: true);

    private static CliTypeIdentity ReferenceType() =>
        CliTypeIdentity.Named(Assembly, "Test", "Reference", isValueType: false);
}
