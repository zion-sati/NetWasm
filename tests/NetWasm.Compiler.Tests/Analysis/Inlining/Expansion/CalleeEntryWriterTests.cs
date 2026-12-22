// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class CalleeEntryWriterTests
{
    private static readonly CilMethodBody Callee =
        Body([Integer, Point], [I(0, CilOperation.Return)]) with { PinnedLocals = [1] };

    private readonly Unassigned _unassigned = new();
    private readonly Zeroing _zeroing = new();
    private readonly CalleeEntryWriter _writer;

    public CalleeEntryWriterTests() => _writer = new(_unassigned, _zeroing);

    // The caller has one local; the arguments follow it, then the callee's locals.
    [Fact]
    public void ArgumentsAreStoredLastFirstInTheirOwnLocals()
    {
        var output = ExpansionShapes.Output();

        var locals = _writer.Write(ExpansionShapes.Inlined(Plan(Instance("Callee", true, Integer, Point), Callee)), output);

        Assert.Equal(new CalleeLocals(1, 3), locals);
        Assert.Equal([Integer, Integer, Point, Integer, Point], output.LocalTypes);
        Assert.Equal(output.LocalTypes.Select(static type => type.StackKind), output.Locals);
        Assert.Equal([4], output.Pinned);
        Assert.Equal(
            [
                ExpansionShapes.Made(CilOperation.StoreLocal, Local(2)), ExpansionShapes.Made(CilOperation.StoreLocal, Local(1)),
                ExpansionShapes.Made(CilOperation.LoadNull), ExpansionShapes.Made(CilOperation.StoreLocal, Local(3)),
            ],
            ExpansionShapes.Written(output));
        Assert.Equal((Callee, 3), _zeroing.Asked);
    }

    // A receiver read as an address and a forwarded argument are not on the stack.
    [Fact]
    public void ABoundReceiverAndForwardedArgumentsAreNotStored()
    {
        var output = ExpansionShapes.Output();
        _writer.Write(
            ExpansionShapes.Inlined(Plan(Instance("Callee", false, Integer, Integer), Callee), I(0, CilOperation.LoadLocalAddress, Local(0)),
                forwarded: (2, I(1, CilOperation.LoadLocal, Local(0)))),
            output);

        Assert.Equal(ExpansionShapes.Made(CilOperation.StoreLocal, Local(2)), ExpansionShapes.Written(output)[0]);
        Assert.Equal(3, output.Instructions.Count);
        // The receiver of a value type is an address.
        Assert.Equal(CliTypeIdentity.ManagedByReference(Point), output.LocalTypes[1]);
    }

    [Fact]
    public void AConstructedValueIsZeroedAfterItsArguments()
    {
        var output = ExpansionShapes.Output();
        _writer.Write(
            ExpansionShapes.Inlined(Plan(Instance(".ctor", false, Integer), Callee), I(0, CilOperation.LoadLocalAddress, Local(0)),
                new ConstructedInstance(0, 4)),
            output);

        Assert.Equal(
            [
                ExpansionShapes.Made(CilOperation.StoreLocal, Local(2)), ExpansionShapes.Made(CilOperation.LoadLocalAddress, Local(0)),
                ExpansionShapes.Made(CilOperation.InitializeObject, new CilOperand.TypeIdentity(Point)),
                ExpansionShapes.Made(CilOperation.LoadNull), ExpansionShapes.Made(CilOperation.StoreLocal, Local(3)),
            ],
            ExpansionShapes.Written(output));
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, ExpansionShapes.Output()));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(ExpansionShapes.Inlined(Plan(Instance("Callee", true), Callee)), null!));
    }

    private sealed class Unassigned : IUnassignedLocalFinder
    {
        public ImmutableArray<int> Find(CilMethodBody body) => [0];
    }

    private sealed class Zeroing : ILocalZeroingWriter
    {
        internal (CilMethodBody Body, int Start) Asked { get; private set; }

        public IEnumerable<(CilOperation Operation, CilOperand Operand)> Zero(CilMethodBody body, IEnumerable<int> locals, int calleeLocalStart)
        {
            Asked = (body, calleeLocalStart);
            return locals.SelectMany<int, (CilOperation, CilOperand)>(local =>
                [(CilOperation.LoadNull, new CilOperand.None()), (CilOperation.StoreLocal, Local(calleeLocalStart + local))]);
        }
    }
}
