// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

// The members, descriptor types and fakes the descriptor actors' tests share.
internal static class DescriptorShapes
{
    internal static readonly AssemblyIdentity Assembly = new("Descriptors");
    internal static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", isValueType: false);
    internal static readonly TypeDefinitionModel DescriptorType =
        new(Key(0x02000009), "System.Reflection", "Descriptor", IsValueType: false, [], []);

    internal static EntityKey Key(int token) => new(Assembly, token);

    internal static MethodDefinitionModel Definition(string name, int token = 0x06000001, bool isStatic = false) => new(
        Key(token), Key(0x02000001), name, isStatic, MethodSignatureModel.Create(CliValueKind.Void), 1);

    internal static MethodInstanceModel Method(string name, int token = 0x06000001) => Instance(Definition(name, token));

    internal static MethodInstanceModel Instance(MethodDefinitionModel definition) => new(definition, Owner, [], definition.Signature);

    internal static PropertyInstanceModel Property(string name, MethodInstanceModel? getter, MethodInstanceModel? setter) => new(
        new PropertyDefinitionModel(Key(0x17000001), Key(0x02000001), name, Integer, [], getter?.Definition.Key, setter?.Definition.Key),
        Owner,
        Integer,
        [],
        getter,
        setter);

    internal static DescriptorReservation<T> Reserved<T>(T value) => new(value, DescriptorType, new ObjectLayout(77, 8, []), 64);

    internal static ReachableProgram Program() => new(
        Definition("Entry"),
        ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(),
        [], [], [], [], [], [], [], [], []);

    internal static ManagedTypeLayouts Layouts() => new(
        ImmutableDictionary<EntityKey, ObjectLayout>.Empty,
        ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty,
        ImmutableDictionary<string, ObjectLayout>.Empty,
        ImmutableDictionary<CliTypeIdentity, ObjectLayout>.Empty,
        new ManagedValueLayoutState(),
        WasmTargetLayout.Wasm32,
        0, 0, 0, 0);

    internal static string Fails(Action action)
    {
        var exception = Assert.Throws<CompilerException>(action);
        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
        return exception.Diagnostic.Message;
    }

    // Records each field written, in order.
    internal sealed class Fields : IDescriptorFieldWriter
    {
        internal List<(string Name, DescriptorValue Value)> Written { get; } = [];

        public void Write(byte[] descriptor, TypeDefinitionModel type, string fieldName, DescriptorValue value)
        {
            Assert.Same(DescriptorType, type);
            Written.Add((fieldName, value));
        }
    }

    internal sealed class Owners : IDescriptorOwnerWriter
    {
        internal List<CliTypeIdentity> Written { get; } = [];

        public void Write(byte[] descriptor, TypeDefinitionModel type, CliTypeIdentity declaringType) => Written.Add(declaringType);
    }

    internal sealed class Names : IDescriptorNameWriter
    {
        internal List<(string Identity, string Name)> Written { get; } = [];

        public void Write(byte[] descriptor, TypeDefinitionModel type, string identity, string name) => Written.Add((identity, name));
    }

    // The owner's id is 1, an integer's 2 and any other type's 3.
    internal sealed class TypeIds : IDescriptorTypeIdResolver
    {
        public int Resolve(CliTypeIdentity type) => type.Equals(Owner) ? 1 : type.Equals(Integer) ? 2 : 3;
    }

    // Each named field lies at the offset given.
    internal sealed class Offsets(params (string Name, int Offset)[] fields) : IDescriptorFieldOffsetResolver
    {
        public int Resolve(TypeDefinitionModel descriptorType, string fieldName) =>
            fields.Single(field => field.Name == fieldName).Offset;
    }
}
