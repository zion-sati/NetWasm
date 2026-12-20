// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// What one instruction may change of the field reads a method keeps or moves: a store into an explicit layout is a
// store of a type not known, a store to a slot whose address the method takes overwrites what the slot's type holds,
// a static that cannot be described may run any code, a static access runs its type's initializer only where the
// classifier says it may, and a call changes nothing only when it is a pure Math one.
public sealed class FieldLoadEffectsTests
{
    private static readonly EntityKey Type = new(ValidationTestData.Assembly, 0x02000001);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Theory]
    [InlineData(false, "Primitive")]
    [InlineData(true, "Struct")]
    public void AStoreIntoAnExplicitLayoutOverwritesAsATypeNotKnown(bool explicitLayout, string overwrites)
    {
        var field = new FieldDefinitionModel(new(ValidationTestData.Assembly, 0x04000001), Type, "X", Int32, false)
        {
            ExplicitOffset = explicitLayout ? 0 : null,
        };

        var effect = Effects(new OneField(field)).Create(Body([(CilOperation.StoreField, new CilOperand.Entity(field.Key))])).Of(0);

        Assert.Equal(new FieldLoadEffect.FieldStore(field.Key) { Overwrites = Enum.Parse<FieldContainer>(overwrites) }, effect);
    }

    // A managed pointer may point into a slot whose address the method takes, so a store to it is a store through one.
    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "Primitive")]
    public void AStoreToAnAddressTakenSlotOverwritesWhatItsTypeHolds(bool addressTaken, string? overwrites)
    {
        (CilOperation, CilOperand)[] address = [(CilOperation.LoadLocalAddress, new CilOperand.Index(0)), (CilOperation.Pop, new CilOperand.None())];
        var body = Body([.. addressTaken ? address : [], (CilOperation.StoreLocal, new CilOperand.Index(0))]) with
        {
            LocalSignatureTypes = [Int32],
        };

        var effect = Effects(new NoFields()).Create(body).Of(body.Instructions.Length - 1);

        Assert.Equal(new FieldLoadEffect.SlotStore((false, 0))
        {
            Overwrites = overwrites is null ? null : Enum.Parse<FieldContainer>(overwrites),
        }, effect);
    }

    // A static in an explicit layout may overlap another, so its access is as one of any field.
    [Fact]
    public void AStaticThatCannotBeDescribedMayChangeEveryField()
    {
        var field = new FieldDefinitionModel(new(ValidationTestData.Assembly, 0x04000001), Type, "S", Int32, true) { ExplicitOffset = 0 };

        var effect = Effects(new OneField(field)).Create(Body([(CilOperation.LoadStaticField, new CilOperand.Entity(field.Key))])).Of(0);

        Assert.Same(FieldLoadEffect.Everything.Instance, effect);
    }

    // A static access asks the classifier about the field's declaring type. A load of a type whose initializer may run
    // there may run any code (it changes the reference an array element holds too); a store also names its field and
    // overwrites what its type holds. Where no initializer runs, the access only names the store.
    [Theory]
    [InlineData(CilOperation.LoadStaticField, true)]
    [InlineData(CilOperation.LoadStaticField, false)]
    [InlineData(CilOperation.StoreStaticField, true)]
    [InlineData(CilOperation.StoreStaticField, false)]
    [InlineData(CilOperation.LoadStaticFieldAddress, true)]
    [InlineData(CilOperation.LoadStaticFieldAddress, false)]
    public void AStaticAccessRunsAnInitializerWhereTheClassifierSaysItMay(CilOperation operation, bool runs)
    {
        var field = new FieldDefinitionModel(new(ValidationTestData.Assembly, 0x04000001), Type, "S", Int32, true);
        var classifier = new RecordingStaticInitializers(runs);

        var effect = Effects(new OneField(field), classifier).Create(Body([(operation, new CilOperand.Entity(field.Key))])).Of(0);

        var stores = operation == CilOperation.StoreStaticField;
        Assert.Equal(new FieldLoadEffect.StaticAccess(Type.ToString(), stores ? field.Key : null, runs)
        {
            Overwrites = stores ? FieldContainer.Primitive : null,
        }, effect);
        Assert.Equal([Type], classifier.Asked);
        Assert.Equal(runs, effect.ChangesReferenceElements);
    }

    [Theory]
    [InlineData(CilOperation.Call, "System.Math", true)]
    [InlineData(CilOperation.CallVirtual, "System.Math", false)]
    [InlineData(CilOperation.Call, "System.Text.Rune", false)]
    public void OnlyACallToAPureMathMethodChangesNoField(CilOperation operation, string declaringType, bool changesNone)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.F8, CliValueKind.F8);
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000002), Type, "Sqrt", true, signature, 1);
        var name = declaringType.Split('.');
        // System's types are CoreLib's, as in a program.
        var target = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), string.Join('.', name[..^1]), name[^1], isValueType: false), [],
            signature);

        var effect = new FieldLoadEffectsFactory(new OneCall(target), new PureMathCallClassifier(), NoVersionMarks.Instance, new NoFields(),
                new OverwrittenContainerFinder(), FixedStaticAccessInitializers.Running)
            .Create(Body([(operation, new CilOperand.Entity(definition.Key))])).Of(0);

        Assert.Same(changesNone ? FieldLoadEffect.None.Instance : FieldLoadEffect.Everything.Instance, effect);
    }

    // A loop version's marks return their first argument and change nothing; another intrinsic, as a call, may change
    // anything.
    [Theory]
    [InlineData(RuntimeIntrinsic.InBoundsIndex, true)]
    [InlineData(RuntimeIntrinsic.NonZeroAddress, true)]
    [InlineData(RuntimeIntrinsic.UnsafeAdd, false)]
    public void AMarkChangesNoField(RuntimeIntrinsic intrinsic, bool changesNone)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference);
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000003), Type, "Of", true, signature, 1);
        var target = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System.Runtime.CompilerServices", "Marks", isValueType: false), [],
            signature);

        var effect = new FieldLoadEffectsFactory(new OneCall(target), new PureMathCallClassifier(),
                new VersionMarkReader(new OneIntrinsic(definition.Key, intrinsic)), new NoFields(), new OverwrittenContainerFinder(),
                FixedStaticAccessInitializers.Running)
            .Create(Body([(CilOperation.Call, new CilOperand.Entity(definition.Key))])).Of(0);

        Assert.Same(changesNone ? FieldLoadEffect.None.Instance : FieldLoadEffect.Everything.Instance, effect);
    }

    [Fact]
    public void RejectsAMissingMarkReader() =>
        Assert.Throws<ArgumentNullException>(() => new FieldLoadEffectsFactory(new OneCall(null), new PureMathCallClassifier(), null!,
            new NoFields(), new OverwrittenContainerFinder(), FixedStaticAccessInitializers.Running));

    [Fact]
    public void TheEffectsRejectAMissingMarkReader() =>
        Assert.Throws<ArgumentNullException>(() => new FieldLoadEffects(new OneCall(null), new PureMathCallClassifier(), null!,
            new NoFields(), new OverwrittenContainerFinder(), FixedStaticAccessInitializers.Running, Body([])));

    private static FieldLoadEffectsFactory Effects(IFieldRepository fields, IStaticAccessInitializerClassifier? initializers = null) =>
        new(new OneCall(null), new PureMathCallClassifier(), NoVersionMarks.Instance, fields, new OverwrittenContainerFinder(),
            initializers ?? FixedStaticAccessInitializers.Running);

    private static CilMethodBody Body((CilOperation Operation, CilOperand Operand)[] code) =>
        new(new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), Type, "Probe", true,
                MethodSignatureModel.Create(CliValueKind.Void), 1),
            2, [CliValueKind.I4], [.. code.Select(static (instruction, offset) =>
                new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);

    private sealed class OneIntrinsic(EntityKey key, RuntimeIntrinsic value) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method == key ? value : default;
            return method == key;
        }
    }

    private sealed class OneCall(MethodInstanceModel? target) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => target;
    }

    private sealed class OneField(FieldDefinitionModel field) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == field.Key ? field : throw new KeyNotFoundException();
    }

    private sealed class RecordingStaticInitializers(bool runs) : IStaticAccessInitializerClassifier
    {
        public List<EntityKey> Asked { get; } = [];

        public bool MayRunInitializer(EntityKey type)
        {
            Asked.Add(type);
            return runs;
        }
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new KeyNotFoundException();
    }
}
