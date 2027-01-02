// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

// The finder over in-memory bodies: void Run(ref Reader, ref int) of a ref struct Reader, with the locals ref int, ref int,
// ref Reader, int and native int. What holds an address in a frame is read at the body's last instruction but one.
public sealed class FrameAddressFinderTests
{
    private const CliValueKind Address = CliValueKind.ManagedAddress;
    private const int First = 0;
    private const int Second = 1;
    private const int OfReader = 2;
    private const int Number = 3;
    private const int Pointer = 4;

    private static readonly AssemblyIdentity Assembly = new("FrameAddresses");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Reader = CliTypeIdentity.Named(Assembly, "Tests", "Reader", true);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);
    private static readonly CliTypeIdentity ToReader = CliTypeIdentity.ManagedByReference(Reader);
    private static readonly CliTypeIdentity ToNumber = CliTypeIdentity.ManagedByReference(Int32);

    private static readonly RootSource ReaderArgument = new(RootSourceKind.ManagedAddressArgument, 0);
    private static readonly RootSource ReaderLocal = new(RootSourceKind.ManagedAddressLocal, OfReader);

    // Beside the argument and the local that address a ref struct, which always do: what else holds an address in a frame.
    [Theory]
    [InlineData("a local's address", "stack 0")]
    [InlineData("an argument's address", "stack 0")]
    [InlineData("the ref struct's address", "stack 0")]
    [InlineData("a field of the ref struct", "stack 0")]
    [InlineData("a field a pointer addresses", "")]
    [InlineData("an address argument", "")]
    [InlineData("an element past a local", "stack 0")]
    [InlineData("a local past an offset", "stack 0")]
    [InlineData("a local less an offset", "stack 0")]
    [InlineData("a copy on the stack", "stack 0, stack 1")]
    [InlineData("an address below a number", "stack 0")]
    [InlineData("an address another method returned", "")]
    [InlineData("the ref struct's address, returned", "stack 0")]
    [InlineData("an address before a call", "stack 0")]
    [InlineData("an address before one a call took and one it returned", "stack 0")]
    [InlineData("an address before a call named by its definition", "")]
    [InlineData("an address before a branch", "")]
    [InlineData("a local that holds one", "local 0, stack 0")]
    [InlineData("a local that holds one or an argument's", "")]
    [InlineData("a local copied from one that holds one", "local 0, local 1, stack 0")]
    [InlineData("a local copied from one that holds an argument's", "")]
    [InlineData("locals copied from each other", "local 0, local 1, stack 0")]
    [InlineData("a local whose address is taken", "")]
    [InlineData("a local copied from a pointer", "")]
    [InlineData("a pointer that holds one", "")]
    public void AnAddressInAFrameIsFound(string shape, string expected)
    {
        var body = Shape(shape);
        var at = body.Body.Instructions[^2].Offset;

        var found = Finder().Find(body, new HashSet<int> { at })[at];

        var holders = found.Except([ReaderArgument, ReaderLocal]).OrderBy(static source => source.Kind).ThenBy(static source => source.Index)
            .Select(static source => (source.Kind == RootSourceKind.ManagedAddressLocal ? "local " : "stack ") + source.Index)
            // A local nothing stores to holds nothing.
            .Where(holder => holder != "local 1" || expected.Contains("local 1", StringComparison.Ordinal) || Stores(body, Second))
            .Where(holder => holder != "local 0" || expected.Contains("local 0", StringComparison.Ordinal) || Stores(body, First));
        Assert.Equal(expected, string.Join(", ", holders));
        Assert.Contains(ReaderArgument, found);
        Assert.Contains(ReaderLocal, found);
    }

    // Whatever is stored to it, a local of that type addresses a ref struct.
    [Fact]
    public void ALocalOfARefStructsAddressAlwaysHoldsOne()
    {
        var body = new Code().Call(ToReader).Do(CilOperation.StoreLocal, OfReader, 1).Do(CilOperation.LoadLocal, OfReader, 0, Address).Used();

        Assert.Contains(ReaderLocal, Finder().Find(body, new HashSet<int> { 3 })[3]);
    }

    // Code no path reaches has no stated stack, and stores nothing.
    [Fact]
    public void CodeThatNeverRunsIsNotRead()
    {
        var body = new Code().Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, First, 1)
            .Jump(5).Unreached(CilOperation.LoadArgument, 1).Unreached(CilOperation.StoreLocal, First)
            .Do(CilOperation.LoadLocal, First, 0, Address).Used();

        Assert.Contains(new(RootSourceKind.ManagedAddressEvaluationStack, 0), Finder().Find(body, new HashSet<int> { 6 })[6]);
    }

    [Fact]
    public void OnlyTheInstructionsAskedAboutAreAnswered()
    {
        var body = Shape("a local's address");

        Assert.Empty(Finder().Find(body, new HashSet<int>()));
        Assert.Equal([1], Finder().Find(body, new HashSet<int> { 1 }).Keys);
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, null!));
        Assert.Throws<ArgumentNullException>(() => new FrameAddressFinder(null!));
    }

    private static FrameAddressFinder Finder() => new(new ReaderAddresses());

    private static bool Stores(ManagedMethodBody body, int local) => body.Body.Instructions.Any(instruction =>
        instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } && stored == local);

    private static ManagedMethodBody Shape(string shape)
    {
        var code = new Code();
        return shape switch
        {
            "a local's address" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address),
            "an argument's address" => code.Do(CilOperation.LoadArgumentAddress, 1, 0, Address),
            "the ref struct's address" => code.Do(CilOperation.LoadArgument, 0, 0, Address),
            "a field of the ref struct" => code.Do(CilOperation.LoadArgument, 0, 0, Address).Field(),
            "a field a pointer addresses" => code.Do(CilOperation.LoadLocal, Pointer, 0, CliValueKind.NativeInt).Field(),
            "an address argument" => code.Do(CilOperation.LoadArgument, 1, 0, Address),
            "an element past a local" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Literal().Plain(CilOperation.Add, 2, Address),
            "a local past an offset" => code.Literal().Do(CilOperation.LoadLocalAddress, Number, 0, Address).Plain(CilOperation.Add, 2, Address),
            "a local less an offset" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Literal().Plain(CilOperation.Subtract, 2, Address),
            "a copy on the stack" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Plain(CilOperation.Duplicate, 0, Address),
            "an address below a number" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Literal().Plain(CilOperation.Negate, 1, CliValueKind.I4),
            "an address another method returned" => code.Call(ToNumber),
            "the ref struct's address, returned" => code.Call(ToReader),
            "an address before one a call took and one it returned" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address)
                .Do(CilOperation.LoadLocalAddress, Number, 0, Address).Call(ToNumber, ToNumber),
            "an address before a call named by its definition" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address)
                .Add(CilOperation.Call, new CilOperand.Entity(new(Assembly, 0x06000002)), 0, []),
            "an address before a call" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Call(null),
            "an address before a branch" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Jump(2),
            "a local that holds one" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, First, 1)
                .Do(CilOperation.LoadLocal, First, 0, Address),
            "a local that holds one or an argument's" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, First, 1)
                .Do(CilOperation.LoadLocal, First, 0, Address).Plain(CilOperation.Pop, 1).Do(CilOperation.LoadArgument, 1, 0, Address)
                .Do(CilOperation.StoreLocal, First, 1).Do(CilOperation.LoadLocal, First, 0, Address),
            "a local copied from one that holds one" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, First, 1)
                .Copy(First, Second).Do(CilOperation.LoadLocal, Second, 0, Address),
            "a local copied from one that holds an argument's" => code.Copy(First, Second).Do(CilOperation.LoadArgument, 1, 0, Address)
                .Do(CilOperation.StoreLocal, First, 1).Do(CilOperation.LoadLocal, Second, 0, Address),
            "locals copied from each other" => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, First, 1)
                .Copy(First, Second).Copy(Second, First).Do(CilOperation.LoadLocal, Second, 0, Address),
            "a local whose address is taken" => code.Do(CilOperation.LoadLocalAddress, First, 0, Address).Plain(CilOperation.Pop, 1)
                .Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, First, 1).Do(CilOperation.LoadLocal, First, 0, Address),
            "a local copied from a pointer" => code.Do(CilOperation.LoadLocal, Pointer, 0, CliValueKind.NativeInt).Do(CilOperation.StoreLocal, First, 1)
                .Do(CilOperation.LoadLocal, First, 0, Address),
            _ => code.Do(CilOperation.LoadLocalAddress, Number, 0, Address).Do(CilOperation.StoreLocal, Pointer, 1)
                .Do(CilOperation.LoadLocal, Pointer, 0, CliValueKind.NativeInt),
        } is { } done ? done.Used() : throw new InvalidOperationException();
    }

    private sealed class ReaderAddresses : IRefStructAddressClassifier
    {
        public bool Classify(CliTypeIdentity type) => type.Equals(ToReader);
    }

    // Instructions with the stack each starts with.
    private sealed class Code
    {
        private readonly List<CilInstruction> _instructions = [];
        private readonly Dictionary<int, ImmutableArray<CliValueKind>> _stacks = [];
        private ImmutableArray<CliValueKind> _stack = [];

        public Code Do(CilOperation operation, int index, int pops, params CliValueKind[] pushes) =>
            Add(operation, new CilOperand.Index(index), pops, pushes);

        public Code Plain(CilOperation operation, int pops, params CliValueKind[] pushes) => Add(operation, new CilOperand.None(), pops, pushes);

        public Code Literal() => Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(4), 0, CliValueKind.I4);

        public Code Field() => Add(CilOperation.LoadFieldAddress, new CilOperand.Entity(new(Assembly, 0x04000001)), 1, Address);

        public Code Copy(int from, int to) => Do(CilOperation.LoadLocal, from, 0, Address).Do(CilOperation.StoreLocal, to, 1);

        // A call of a method with no parameters.
        public Code Call(CliTypeIdentity? returned, params ImmutableArray<CliTypeIdentity> taken)
        {
            var signature = returned is null ? new MethodSignatureModel(CliValueKind.Void, []) : new MethodSignatureModel(returned, taken);
            var definition = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000001), "Get", true, signature, 1);
            return Add(CilOperation.Call, new CilOperand.MethodInstance(new(definition, Owner, [], signature)), taken.Length, returned is null ? [] : [Address]);
        }

        public Code Jump(int target) => Add(CilOperation.Branch, new CilOperand.BranchTarget(target), 0);

        public Code Unreached(CilOperation operation, int index)
        {
            _instructions.Add(new(_instructions.Count, _instructions.Count + 1, operation, new CilOperand.Index(index)));
            return this;
        }

        // The instruction the test asks about, which leaves the stack as it is, and a return.
        public ManagedMethodBody Used()
        {
            Plain(CilOperation.Nop, 0);
            Plain(CilOperation.Return, 0);
            var signature = new MethodSignatureModel(CliTypeIdentity.Primitive("void", CliValueKind.Void), [ToReader, ToNumber]);
            var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
            var instance = new MethodInstanceModel(definition, Owner, [], signature);
            var body = new CilMethodBody(definition, 4, [Address, Address, Address, CliValueKind.I4, CliValueKind.NativeInt], [.. _instructions])
            {
                MethodInstance = instance,
                LocalSignatureTypes = [ToNumber, ToNumber, ToReader, Int32, CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt)],
            };
            var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
            return new(instance, new ValidatedControlFlowGraph(graph,
                graph.Blocks.ToImmutableDictionary(static block => block.Index, block => _stacks.GetValueOrDefault(block.Instructions[0].Offset, [])),
                _stacks.ToImmutableDictionary()));
        }

        public Code Add(CilOperation operation, CilOperand operand, int pops, params CliValueKind[] pushes)
        {
            _stacks[_instructions.Count] = _stack;
            _instructions.Add(new(_instructions.Count, _instructions.Count + 1, operation, operand));
            _stack = [.. _stack[..^pops], .. pushes];
            return this;
        }
    }
}
