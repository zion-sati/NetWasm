// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

// Static methods over lists of code, their offsets their places in the list, and the graphs of them.
internal static class RangeFixture
{
    private static readonly AssemblyIdentity Assembly = new("range-actor-tests");

    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity LongType = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    public static readonly CliTypeIdentity DoubleType = CliTypeIdentity.Primitive("r8", CliValueKind.F8);

    public static CliTypeIdentity Primitive(string name, CliValueKind kind = CliValueKind.I4) => CliTypeIdentity.Primitive(name, kind);

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static CilInstruction I(CilOperation operation, int index) => At(0, operation, new CilOperand.Index(index));

    public static (CilOperation, CilOperand?) Code(CilOperation operation, CilOperand? operand = null) => (operation, operand);

    public static (CilOperation, CilOperand?) Code(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    public static (CilOperation, CilOperand?) Jump(CilOperation operation, int offset) => (operation, new CilOperand.BranchTarget(offset));

    public static CilMethodBody Body(CliTypeIdentity[] parameters, CliTypeIdentity[] locals,
        params (CilOperation Operation, CilOperand? Operand)[] code) => Body(parameters, locals, instance: false, [], code);

    public static CilMethodBody Body(CliTypeIdentity[] parameters, CliTypeIdentity[] locals, bool instance,
        CilExceptionRegion[] regions, params (CilOperation Operation, CilOperand? Operand)[] code)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Probe", !instance,
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]), 1);
        return new CilMethodBody(method, 8, [.. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, index) => At(index, instruction.Operation, instruction.Operand))])
        {
            LocalSignatureTypes = [.. locals],
            ExceptionRegions = [.. regions],
        };
    }

    public static ControlFlowGraph Graph(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);

    public static ValidatedControlFlowGraph Validated(CilMethodBody body) =>
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository())
            .Validate(Graph(body));

    public static IntegerRange R(long low, long high) => new(low, high);

    public static RangeValue Value(long low, long high, int slot = -1, ComparisonTest? test = null) => new(R(low, high), slot, test);

    public static ImmutableList<RangeValue>.Builder Stack(params RangeValue[] values) => ImmutableList.CreateRange(values).ToBuilder();

    public static string Show(IEnumerable<RangeValue> values) =>
        string.Join(" ", values.Select(value => $"{Show(value.Range)}@{value.Slot}"));

    public static string Show(IntegerRange? range) => range is { } known ? $"[{known.Low},{known.High}]" : "?";

    public static string Show(IEnumerable<IntegerRange?> ranges) => string.Join(" ", ranges.Select(Show));

    private sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
