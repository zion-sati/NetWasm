// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// ValueType.Equals asks a field through Equals(object), and the compiler asks one of the core library's structs through its
// Equals(T) instead, without a box (StructFieldMethodResolver). That is right only where the two answer alike for every
// value: each struct the compiler asks that way is taken from the core library's metadata, and either its Equals(object) is
// "a T, and Equals(T)", or it is listed here with what both compare. StructEqualityCorpusTests compares them on values.
public sealed class StructComparisonLibraryAuditTests
{
    private static readonly ImmutableSortedDictionary<string, string> BothCompare = new Dictionary<string, string>
    {
        ["System.DateOnly"] = "the day number",
        ["System.DateTime"] = "the ticks, through ==",
        ["System.DateTimeOffset"] = "the UTC ticks",
        ["System.Decimal"] = "the numbers, through DecCalc.Equals",
        ["System.Diagnostics.ActivitySpanId"] = "the hexadecimal string",
        ["System.Diagnostics.ActivityTraceId"] = "the hexadecimal string",
        ["System.Guid"] = "the 16 bytes, through EqualsCore",
        ["System.Index"] = "the value with its from-end bit",
        ["System.Memory`1"] = "the object, the index and the length: another Memory<T> is no ReadOnlyMemory<T>",
        ["System.ModuleHandle"] = "the module",
        ["System.Numerics.TotalOrderIeee754Comparer`1"] = "nothing: any two are equal",
        ["System.Range"] = "the start and the end, each through Index.Equals(Index)",
        ["System.ReadOnlyMemory`1"] = "the object, the index and the length: another ReadOnlyMemory<T> is no Memory<T>",
        ["System.TimeOnly"] = "the ticks",
        ["System.ValueTuple"] = "nothing: any two are equal",
    }.ToImmutableSortedDictionary(StringComparer.Ordinal);

    // What "a T, and Equals(T)" is made of besides the call.
    private static readonly ImmutableHashSet<CilOperation> TestAndCall =
    [
        CilOperation.Nop, CilOperation.LoadArgument, CilOperation.IsInstance, CilOperation.BranchIfFalse, CilOperation.Branch,
        CilOperation.UnboxAny, CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.LoadInt32, CilOperation.Return,
    ];

    [Fact]
    public void BothEqualsOfAStructAskedWithoutABoxAnswerAlike()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StructComparisonAudit", "public static class EntryPoint { public static int Run(int input) => input; }");
        using var compilation = MetadataCompilationTestFactory.Load(assembly, [assets.CoreLib]);
        var types = MetadataCompilationTestActors.TypeDefinitions(compilation.Snapshot);
        var methods = MetadataCompilationTestActors.Methods(compilation.Snapshot);
        var bodies = MetadataCompilationTestActors.MethodBodies(compilation.Snapshot);
        var identities = MetadataCompilationTestActors.TypeIdentities(compilation.Snapshot);
        var asking = new StructFieldMethodResolver(types, methods, new NullableTypeResolver());

        var asked = compilation.Snapshot.Types
            .Where(static type => type.IsValueType && type.Key.Assembly.Name == CoreLibrary.Name)
            .Select(type => (Definition: type, Identity: Identity(type)))
            .Where(type => type.Identity.Shape != CliTypeShape.Primitive && Own(type.Definition, "primitive:object") is not null &&
                asking.Resolve(new([], type.Identity, FieldAnswer.OwnMethod), StructComparison.Equality).Definition.Name == "EquatableFieldEquals")
            .ToImmutableArray();
        var others = asked.Where(type => !OnlyTestsAndCalls(type.Definition, type.Identity)).Select(static type => type.Definition.FullName)
            .Order(StringComparer.Ordinal);

        Assert.True(asked.Length > 40, $"only {asked.Length} structs found");
        Assert.Equal(BothCompare.Keys, others);

        CliTypeIdentity Identity(TypeDefinitionModel type)
        {
            var identity = identities.GetTypeIdentity(type.Key);
            return type.GenericArity == 0 ? identity : CliTypeIdentity.GenericInstantiation(identity,
                [.. Enumerable.Range(0, type.GenericArity).Select(static index => CliTypeIdentity.GenericParameter(method: false, index))]);
        }

        MethodDefinitionModel? Own(TypeDefinitionModel type, string parameter) => type.Methods.Select(methods.GetMethod).SingleOrDefault(method =>
            method is { IsStatic: false, IsVirtual: true, Name: "Equals", Signature.ParameterSignatureTypes: [var other] } && other.CanonicalName == parameter);

        bool OnlyTestsAndCalls(TypeDefinitionModel type, CliTypeIdentity identity)
        {
            var typed = Own(type, identity.CanonicalName)!;
            var general = Own(type, "primitive:object")!;
            var body = bodies.ReadMethodBody(new MethodInstanceModel(general, identity, [], general.Signature)).Instructions;
            var calls = body.Where(static instruction => instruction.Operation == CilOperation.Call).ToArray();
            return body.All(static instruction => instruction.Operation == CilOperation.Call || TestAndCall.Contains(instruction.Operation)) &&
                body.Count(static instruction => instruction.Operation == CilOperation.BranchIfFalse) == 1 &&
                body.Where(static instruction => instruction.Operation == CilOperation.LoadInt32).All(static instruction => instruction.Operand is CilOperand.ConstantI4 { Value: 0 }) &&
                calls is [{ Operand: CilOperand.MethodInstance { Value: var called } }] && called.Definition.Key == typed.Key;
        }
    }
}
