// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ReliedArgumentFinderTests
{
    private static ReliedArgumentFinder Finder() => new ReliedArgumentFinder(new ParameterAddressReadDecider(new SpanPropertyReadReader(new MethodFacts()), new ParameterFieldLoadReader()));

    [Fact]
    public void NotesStoredArgumentsAndDropsThoseWhoseAddressIsTaken()
    {
        var body = Bodied(Static(1, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4),
            Constant(0, 2), At(1, CilOperation.StoreArgument, 0),
            At(2, CilOperation.LoadArgumentAddress, 1), Instruction(3, CilOperation.Pop),
            At(4, CilOperation.LoadArgumentAddress, 7), Instruction(5, CilOperation.Pop),
            At(6, CilOperation.LoadArgument, 2), Instruction(7, CilOperation.Return));
        HashSet<ScalarConstant>?[] inputs = [Set(1), Set(2), Set(3)];

        var relied = Finder().Find(body, inputs);

        Assert.Equal([0], relied.Stored);
        Assert.Equal([1], Values(relied.Values[0]));
        Assert.Null(relied.Values[1]);
        Assert.Equal([3], Values(relied.Values[2]));
        Assert.Null(relied.Relied[1]);
        Assert.NotSame(relied.Values[2], relied.Relied[2]);
        Assert.Equal([3], Values(relied.Relied[2]));
        Assert.NotNull(inputs[1]);
    }

    [Fact]
    public void KeepsASpanArgumentWhoseAddressOnlyReadsIt()
    {
        var span = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "ReadOnlySpan`1", true),
            [CliTypeIdentity.Primitive("char", CliValueKind.I4)]);
        var read = Static(9) with { DeclaringType = span };
        read = read with { Definition = read.Definition with { Name = "get_Length" } };
        var body = Bodied(Static(1, CliValueKind.ValueType), At(0, CilOperation.LoadArgumentAddress, 0),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(read)), Instruction(2, CilOperation.Return));

        var relied = Finder().Find(body, [[new ScalarConstant.SpanLength(3)]]);

        Assert.NotNull(relied.Values[0]);
    }

    // What reads a default struct before its address goes elsewhere is found on its own (UnchangedParameterReadFinder).
    [Fact]
    public void KeepsADefaultStructWhoseAddressIsTaken()
    {
        var body = Bodied(Static(1, CliValueKind.ValueType, CliValueKind.ValueType, CliValueKind.ValueType),
            At(0, CilOperation.LoadArgumentAddress, 0), Instruction(1, CilOperation.Pop),
            At(2, CilOperation.LoadArgumentAddress, 1), Instruction(3, CilOperation.Pop),
            At(4, CilOperation.LoadArgumentAddress, 2), Instruction(5, CilOperation.Pop), Instruction(6, CilOperation.Return));

        var relied = Finder().Find(body, [[new ScalarConstant.DefaultStruct()], null, [new ScalarConstant.DefaultStruct(), Int(1)]]);

        Assert.Equal(new ScalarConstant.DefaultStruct(), Assert.Single(relied.Values[0]!));
        Assert.Equal(new ScalarConstant.DefaultStruct(), Assert.Single(relied.Relied[0]!));
        Assert.Null(relied.Values[1]);
        Assert.Null(relied.Values[2]);
    }

    [Fact]
    public void CountsTheReceiverBeforeAnInstanceMethodsParameters()
    {
        var method = Static(1, CliValueKind.I4);
        method = method with { Definition = method.Definition with { IsStatic = false } };
        var body = Bodied(method, Constant(0, 2), At(1, CilOperation.StoreArgument, 0),
            Constant(2, 2), At(3, CilOperation.StoreArgument, 1), At(4, CilOperation.LoadArgument, 1),
            Instruction(5, CilOperation.Return));

        var relied = Finder().Find(body, [Set(1)]);

        Assert.Equal([1], relied.Stored);
        Assert.Throws<ArgumentNullException>(() => new ReliedArgumentFinder(null!));
    }
}
