// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectReplacementMethodReaderTests
{
    private static ObjectReplacementMethodReader Reader()
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new HandlerInstructionFinder());
    }

    [Fact]
    public void TheFactsAreTheBodys()
    {
        // try { leave } finally { endfinally } _ = 1;
        var body = Body(new CilBuilder().Branch(CilOperation.Leave, "end").Op(CilOperation.EndFinally)
            .Label("end").Op(CilOperation.LoadInt32, 1).Op(CilOperation.Pop).Return(),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null));
        var entries = new HashSet<int> { 2 };

        var method = Reader().Read(body, entries);

        Assert.Same(body, method.Body);
        Assert.Same(entries, method.Entries);
        Assert.Equal(0, method.Graph.Entry.StartOffset);
        Assert.Equal([CliValueKind.I4], method.EntryStacks[3]);
        Assert.Equal(2, method.Producers.Find(3, 0));
        Assert.Equal([false, true, false, false, false], method.InHandler);
        Assert.Equal([0, 1, 2, 3, 4], method.Indices.OrderBy(static pair => pair.Key).Select(static pair => pair.Value));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(Body(new CilBuilder().Return()), null!));
    }

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
