// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// Which methods of a direct-await graph can suspend. A graph is one entry a method: its name, ! when it has an await of
// its own that may not be complete, ? when its source cannot be read, and the methods it awaits directly.
public sealed class RuntimeAsyncSuspensionFactsTests
{
    [Theory]
    [InlineData("A", "")]
    [InlineData("A!", "A")]
    [InlineData("A?", "A")]
    [InlineData("A:B B", "")]
    [InlineData("A:B B!", "AB")]
    [InlineData("A!:B B", "A")]
    [InlineData("A:B B:A", "")]
    [InlineData("A:B B:AC C!", "ABC")]
    [InlineData("A:B B:AC C", "")]
    [InlineData("A:B B:C C:AB", "")]
    [InlineData("A:B B:C C!:B", "ABC")]
    [InlineData("A:BC B C:B", "")]
    [InlineData("A:BC B! C", "AB")]
    [InlineData("A:A", "")]
    public void AMethodSuspendsWhenAnAwaitItReachesMay(string graph, string suspending)
    {
        var methods = new Graph(graph);
        var facts = new RuntimeAsyncSuspensionFacts(methods, () => new FakeRuntimeAsyncMembers(), methods);

        var found = methods.Names.Where(name => facts.CanSuspend(Graph.Named(name)));

        Assert.Equal(suspending, string.Concat(found));
        Assert.Equal(methods.Names.Count(), methods.Reads);
        Assert.All(methods.Helpers, helpers => Assert.Equal(new FakeRuntimeAsyncMembers().AsyncHelpers, helpers));
    }

    [Fact]
    public void ItsMethodAndItsCollaboratorsAreRequired()
    {
        var methods = new Graph("A");

        Assert.Throws<ArgumentNullException>("awaitClassifier", () => new RuntimeAsyncSuspensionFacts(methods, () => null!, null!));
        Assert.Throws<ArgumentNullException>("method", () =>
            new RuntimeAsyncSuspensionFacts(methods, () => null!, methods).CanSuspend(null!));
        Assert.True(new AnyRuntimeAsyncMethodMaySuspend().CanSuspend(Graph.Named('A')));
    }

    // Each method's body calls the methods it awaits; one more instruction stands for its own await.
    private sealed class Graph(string text) : IRuntimeAsyncSourceReader, IRuntimeAsyncAwaitClassifier
    {
        private readonly Dictionary<char, string> _entries = text.Split(' ').ToDictionary(entry => entry[0], entry => entry[1..]);

        public IEnumerable<char> Names => _entries.Keys;
        public int Reads { get; private set; }
        public List<EntityKey> Helpers { get; } = [];

        public static MethodInstanceModel Named(char name) => Method(name.ToString(), Task(), token: 0x06000000 | name);

        public CilMethodBody Read(MethodInstanceModel method)
        {
            Reads++;
            var entry = _entries[method.Definition.Name[0]];
            if (entry.StartsWith('?')) throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedCil, "unreadable"));
            var steps = entry.SkipWhile(letter => letter is '!' or ':').Select(callee =>
                (CilOperation.Call, (CilOperand?)new CilOperand.MethodInstance(Named(callee)))).ToList();
            if (entry.StartsWith('!')) steps.Add((CilOperation.Nop, null));
            return Body([.. steps]);
        }

        public ImmutableArray<RuntimeAsyncAwait> Classify(CilMethodBody body, EntityKey helpers)
        {
            Helpers.Add(helpers);
            return [.. body.Instructions.Select((instruction, index) => new RuntimeAsyncAwait(index, Method("Await"), Task(), false,
                instruction.Operation == CilOperation.Call ? instruction.Offset : null, null, [], false, null))];
        }
    }
}
