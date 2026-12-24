// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// What the narrowing coercion tests share: the fixture's types, a body typed with them and its validated graph.
internal static class NarrowingFixtures
{
    public static readonly AssemblyIdentity Fixture = new("fixture");
    public static readonly CliTypeIdentity Int32Type = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Fixture, "Fixture", "Owner", isValueType: false);

    // The conversions to the narrow types: an unsigned byte, a signed byte and an unsigned short.
    public static readonly CilOperand.NumericConversion ToByte = new(8, true, false, false, false);
    public static readonly CilOperand.NumericConversion ToSignedByte = new(8, false, false, false, false);
    public static readonly CilOperand.NumericConversion ToShort = new(16, true, false, false, false);

    public static CliTypeIdentity Type(string name) => CliTypeIdentity.Primitive(name, CliValueKind.I4);

    public static CilMethodBody Typed(CilMethodBody body, CliTypeIdentity[] locals, CliTypeIdentity[]? parameters = null) =>
        body with
        {
            Method = body.Method with { Signature = new MethodSignatureModel(Int32Type, [.. parameters ?? [Int32Type, Int32Type, Int32Type]]) },
            LocalSignatureTypes = [.. locals],
        };

    public static MethodDefinitionModel Definition(string name, CliTypeIdentity returns, params CliTypeIdentity[] parameters) =>
        new(new(Fixture, 0x06000002), new(Fixture, 0x02000003), name, true, new MethodSignatureModel(returns, [.. parameters]), 1);

    public static CilOperand.MethodInstance Call(string name, CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var definition = Definition(name, returns, parameters);
        return new(new MethodInstanceModel(definition, Owner, [], definition.Signature));
    }

    public static ValidatedControlFlowGraph Validate(CilMethodBody body)
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    public static StackSlotProducers Producers(ValidatedControlFlowGraph validated) =>
        new(validated.Graph.MethodBody, validated.InstructionEntryStacks);

    // Validation only reads the fixture's field and method by their keys.
    public sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", "Owner", false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) =>
            new(new(Fixture, 0x04000001), new(Fixture, 0x02000003), "Value", CliValueKind.I4, true) { SignatureType = Type("u1") };

        public MethodDefinitionModel GetMethod(EntityKey key) => Definition("Byte", Type("u1"));
    }
}
