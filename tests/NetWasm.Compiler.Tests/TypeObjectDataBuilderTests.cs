// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class TypeObjectDataBuilderTests
{
    private static readonly EntityKey TypeKey = new(ValidationTestData.Assembly, 0x02000040);
    private static readonly WasmTargetLayout Target = WasmTargetLayout.For(WasmTarget.Wasm32);

    private readonly ManagedStaticDataBuildState _state = new();

    // Each Type object is laid out as System.Type's, so a program without that
    // layout reports the broken runtime contract instead of objects of no type.
    [Fact]
    public void ATypeObjectWithoutRuntimeTypesLayoutReportsTheRuntimeContract()
    {
        var exception = Assert.Throws<CompilerException>(() => Build(ValidationTestData.Program(), hasLayout: false, new TypeObjectSubject("App.Shape", 7)));

        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
        Assert.Contains($"'{RuntimeTypeObjects.ClassName}'", exception.Diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AProgramWithoutTypeObjectsNeedsNoLayout()
    {
        Build(ValidationTestData.Program(), hasLayout: false);

        Assert.Empty(_state.Segments);
        Assert.Empty(_state.TypeObjectRuns);
    }

    [Fact]
    public void ObjectsLieInTheOrderOfTheirNames()
    {
        Build(ValidationTestData.Program(), hasLayout: true, new TypeObjectSubject("App.Shape", 7), new TypeObjectSubject("App.Area", 9));

        Assert.True(_state.TypeObjects["App.Area"] < _state.TypeObjects["App.Shape"]);
        Assert.Equal([(3, 9), (3, 7)], _state.Segments.Select(static segment => (
            BinaryPrimitives.ReadInt32LittleEndian(segment.Data.AsSpan()),
            BinaryPrimitives.ReadInt32LittleEndian(segment.Data.AsSpan()[Target.ObjectHeaderSize..]))));
        Assert.Equal([new TypeObjectRun(_state.TypeObjects["App.Area"], 2, 16)], _state.TypeObjectRuns);
    }

    // An edit may add the first GetType of an object of any type.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void TheCacheIsForAGetTypeTheProgramHasOrMayGet(bool reads, bool takesEdits, bool hasCache)
    {
        var body = ValidationTestData.ManagedMethodBody(
        [
            new CilInstruction(0, 1, CilOperation.LoadNull, new CilOperand.None()),
            new CilInstruction(1, 2, reads ? CilOperation.GetObjectType : CilOperation.Nop, new CilOperand.None()),
            new CilInstruction(2, 3, CilOperation.Pop, new CilOperand.None()),
            new CilInstruction(3, 4, CilOperation.Return, new CilOperand.None()),
        ]);
        var program = ValidationTestData.Program() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(body.Method.Definition.Key, body).ToProgramDictionary(),
            Numbers = new ProgramNumbers { SpareTypeIds = takesEdits ? 1 : 0 },
        };

        Build(program, hasLayout: true);

        Assert.Equal(hasCache, _state.TypeObjectCacheAddress != 0);
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var (finder, program, selector, runs, encoder) = (new Types(), ValidationTestData.Program(), new Subjects([]), new TypeObjectRunFinder(), new TypeObjectEncoder());
        var types = new ManagedTypeLayouts([], [], [], [], new(), Target, 0, 0, 0, 0);
        var allocator = new StaticDataAllocator(new(ManagedLayoutSnapshot.StaticDataStart));

        Assert.Throws<ArgumentNullException>("typeFinder", () => new TypeObjectDataBuilder(null!, program, types, selector, Target, _state, allocator, runs, encoder));
        Assert.Throws<ArgumentNullException>("program", () => new TypeObjectDataBuilder(finder, null!, types, selector, Target, _state, allocator, runs, encoder));
        Assert.Throws<ArgumentNullException>("types", () => new TypeObjectDataBuilder(finder, program, null!, selector, Target, _state, allocator, runs, encoder));
        Assert.Throws<ArgumentNullException>("selector", () => new TypeObjectDataBuilder(finder, program, types, null!, Target, _state, allocator, runs, encoder));
        Assert.Throws<ArgumentNullException>("target", () => new TypeObjectDataBuilder(finder, program, types, selector, null!, _state, allocator, runs, encoder));
        Assert.Throws<ArgumentNullException>("state", () => new TypeObjectDataBuilder(finder, program, types, selector, Target, null!, allocator, runs, encoder));
        Assert.Throws<ArgumentNullException>("allocator", () => new TypeObjectDataBuilder(finder, program, types, selector, Target, _state, null!, runs, encoder));
        Assert.Throws<ArgumentNullException>("runs", () => new TypeObjectDataBuilder(finder, program, types, selector, Target, _state, allocator, null!, encoder));
        Assert.Throws<ArgumentNullException>("encoder", () => new TypeObjectDataBuilder(finder, program, types, selector, Target, _state, allocator, runs, null!));
    }

    private void Build(ReachableProgram program, bool hasLayout, params TypeObjectSubject[] subjects)
    {
        var types = new ManagedTypeLayouts(hasLayout ? ImmutableDictionary<EntityKey, ObjectLayout>.Empty.Add(TypeKey, new(3, 16, [])) : [],
            [], [], [], new(), Target, 0, 0, 0, 0);
        new TypeObjectDataBuilder(new Types(), program, types, new Subjects(subjects), Target, _state,
            new StaticDataAllocator(new(ManagedLayoutSnapshot.StaticDataStart)), new TypeObjectRunFinder(), new TypeObjectEncoder()).Build();
    }

    private sealed class Types : ITypeFinder
    {
        public TypeDefinitionModel FindType(string fullName, string feature) => new(TypeKey, "System", "Type", false, [], []);
    }

    private sealed class Subjects(TypeObjectSubject[] subjects) : ITypeObjectSelector
    {
        public IReadOnlyCollection<TypeObjectSubject> Select() => subjects;
    }
}
