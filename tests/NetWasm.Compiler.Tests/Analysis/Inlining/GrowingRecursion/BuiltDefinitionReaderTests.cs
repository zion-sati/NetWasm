// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.GrowingRecursion;

public sealed class BuiltDefinitionReaderTests
{
    private static readonly CliTypeIdentity OfType = CliTypeIdentity.GenericParameter(method: false, 0);
    private static readonly CliTypeIdentity OfMethod = CliTypeIdentity.GenericParameter(method: true, 0);
    private static readonly MethodInstanceModel Run = Instance(Definition(1, "Run"), Box(Int), Long);
    private static readonly MethodInstanceModel InPair = Instance(Definition(2, "InPair"), Pair(Int, Int));

    private static BuiltDefinitions Read(params CilOperand[]? operands) => new BuiltDefinitionReader(new Bodies(operands)).Read(Run);

    private static CilOperand.MethodInstance Call(CliTypeIdentity declaring, params CliTypeIdentity[] arguments) =>
        new(Instance(Definition(3, "Callee"), declaring, arguments));

    // Pair<Box<T>, int> is one, in a call, a field, a type and inside another type.
    [Fact]
    public void ATypeWrittenAroundAParameterIsBuilt()
    {
        var built = Pair(Box(OfType), Int);
        var field = new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, 3), new(Assembly, 4), "Value", CliValueKind.I4, false), built, Int);

        Assert.True(Read(Call(built)).Contains(InPair));
        Assert.True(Read(Call(Int, built)).Contains(InPair));
        Assert.True(Read(new CilOperand.FieldInstance(field)).Contains(InPair));
        Assert.True(Read(new CilOperand.TypeIdentity(CliTypeIdentity.SzArray(built))).Contains(InPair));
        Assert.True(Read(new CilOperand.ExactType(Pair(Int, CliTypeIdentity.SzArray(OfMethod)))).Contains(InPair));
    }

    // Pair<T, int> passes the parameter on as it is, and Pair<Box<int>, int> has none.
    [Fact]
    public void ATypeThatTakesTheParameterItselfIsNot()
    {
        Assert.False(Read(Call(Pair(OfType, Int)), new CilOperand.TypeIdentity(Pair(Box(Int), OfMethod))).Contains(InPair));
        Assert.False(Read(new CilOperand.ConstantI4(1), new CilOperand.TypeIdentity(Box(Box(OfType)))).Contains(InPair));
        Assert.False(Read(Call(Pair(Box(OfType), Int))).Contains(Instance(Definition(3, "Callee"), Int)));
    }

    [Fact]
    public void AMethodWhoseOwnArgumentIsWrittenAroundAParameterIsBuilt()
    {
        var callee = Instance(Definition(3, "Callee"), Int, Int);

        Assert.True(Read(Call(Int, Box(OfMethod))).Contains(callee));
        Assert.False(Read(Call(Int, OfMethod)).Contains(callee));
        Assert.False(Read(Call(Int, Box(Int))).Contains(callee));
    }

    // Once each, whichever way the parameter is handed over.
    [Fact]
    public void TheMethodsAParameterIsHandedToAreItsCallees()
    {
        var own = new CilOperand.MethodInstance(Instance(Definition(4, "Own"), Int, OfMethod));
        var plain = new CilOperand.MethodInstance(Instance(Definition(5, "Plain"), Box(Int), Int));

        Assert.Equal([Definition(3, "Callee").Key, Definition(4, "Own").Key],
            Read(Call(Box(OfType)), Call(OfType), own, plain).Callees.Select(static callee => callee.Definition.Key));
        Assert.Empty(Read(null).Callees);
    }

    [Fact]
    public void AMethodWithoutCodeBuildsNone()
    {
        Assert.Empty(Read(null).Types);
        Assert.Empty(new BuiltDefinitionReader(new Bodies([Call(Box(Box(OfType)))]))
            .Read(Instance(Definition(1, "Run") with { RelativeVirtualAddress = 0 }, Int)).Types);
    }

    [Fact]
    public void EachDefinitionIsReadOnce()
    {
        var bodies = new Bodies([Call(Pair(Box(OfType), Int))]);
        var reader = new CachedBuiltDefinitionReader(new BuiltDefinitionReader(bodies));

        Assert.Same(reader.Read(Run), reader.Read(Instance(Run.Definition, Box(Long), Int)));
        Assert.True(reader.Read(Run).Contains(InPair));
        Assert.Equal(1, bodies.Reads);
        reader.Read(InPair);
        Assert.Equal(2, bodies.Reads);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new BuiltDefinitionReader(null!));
        Assert.Throws<ArgumentNullException>(() => new BuiltDefinitionReader(new Bodies([])).Read(null!));
        Assert.Throws<ArgumentNullException>(() => new CachedBuiltDefinitionReader(null!));
        Assert.Throws<ArgumentNullException>(() => new CachedBuiltDefinitionReader(new BuiltDefinitionReader(new Bodies([]))).Read(null!));
    }

    private sealed class Bodies(CilOperand[]? operands) : ICalleeMethodBodyReader
    {
        public int Reads { get; private set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            Reads++;
            body = operands is null
                ? null
                : new CilMethodBody(method, 1, [], [.. operands.Select((operand, index) => new CilInstruction(index, index + 1, CilOperation.LoadTypeToken, operand))]);
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new InvalidOperationException(method.CanonicalName);
    }
}
