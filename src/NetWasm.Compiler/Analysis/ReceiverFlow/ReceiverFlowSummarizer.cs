// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal interface IReceiverFlowSummarizer
{
    // guarded: the group of each instruction a comparison with typeof guards, by offset (TypeSwitches.TypeSwitchGroup);
    // the calls, reached methods and escaping addresses there go to the summary's guarded parts.
    ReceiverFlowSummary Summarize(ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded = null);
}

// What a method body contributes to the receiver flow graph (RECEIVER_TYPE_FLOW_DESIGN.md, 4.2 and 4.3): where its
// reference values come from and where they go. It runs the body block by block over a symbolic stack whose entries
// are the sources of each value; a block's entry stack is one node per slot, which its predecessors' exit stacks flow
// into. Anything it does not model pushes a top value bounded by what it knows of the value's type.
internal sealed class ReceiverFlowSummarizer(
    ICalledMethodResolver calls,
    ITypeOperandResolver typeOperands,
    IFieldRepository fields,
    IDelegateTypeRecognizer delegates,
    IDispatchSiteKeyBuilder siteKeys,
    Func<string, bool> isDispatchSite,
    IReachingStores reachingStores,
    IRuntimeWrittenFields runtimeFields,
    IReflectionObjectBounds reflectionObjects,
    ITypeIdentityResolver typeIdentities,
    IReceiverFlowInlineArrays inlineArrays,
    IDroppedLoadFinder droppedLoads,
    IAddressCallClassifier addressCalls,
    IAddressUseResolver addressUses,
    IPlacedReferenceReader placedReferences) : IReceiverFlowSummarizer
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    // A string literal is a System.String, whether or not the closure has allocated one yet.
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly IDispatchSiteKeyBuilder _siteKeys = siteKeys ?? throw new ArgumentNullException(nameof(siteKeys));
    private readonly Func<string, bool> _isDispatchSite = isDispatchSite ?? throw new ArgumentNullException(nameof(isDispatchSite));
    private readonly IReachingStores _reachingStores =
        reachingStores ?? throw new ArgumentNullException(nameof(reachingStores));
    private readonly IRuntimeWrittenFields _runtimeFields = runtimeFields ?? throw new ArgumentNullException(nameof(runtimeFields));
    private readonly IReflectionObjectBounds _reflectionObjects =
        reflectionObjects ?? throw new ArgumentNullException(nameof(reflectionObjects));
    private readonly ITypeIdentityResolver _typeIdentities =
        typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IReceiverFlowInlineArrays _inlineArrays = inlineArrays ?? throw new ArgumentNullException(nameof(inlineArrays));
    private readonly IDroppedLoadFinder _droppedLoads = droppedLoads ?? throw new ArgumentNullException(nameof(droppedLoads));
    private readonly IAddressCallClassifier _addressCalls = addressCalls ?? throw new ArgumentNullException(nameof(addressCalls));
    private readonly IAddressUseResolver _addressUses = addressUses ?? throw new ArgumentNullException(nameof(addressUses));
    private readonly IPlacedReferenceReader _placedReferences =
        placedReferences ?? throw new ArgumentNullException(nameof(placedReferences));

    public ReceiverFlowSummary Summarize(ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded = null)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new Run(this, body, guarded).Summarize();
    }

    // A value on the symbolic stack: the sources of a reference, the node an address points at, or the methods a
    // function pointer may name. An empty value is null or not a reference.
    private sealed record Slot(ImmutableArray<FlowSource> Sources)
    {
        public static Slot Empty { get; } = new(ImmutableArray<FlowSource>.Empty);

        // An address of a local, argument or field the analysis has a node for.
        public FlowNodeKey? Address { get; init; }

        public bool ReferenceAddress { get; init; }

        // The nodes a load through the address reads, where they are not just Address: a by-reference variable's
        // location is written at its Write node and read at its Read and Write nodes.
        public ImmutableArray<FlowNodeKey> Reads { get; init; } = [];

        public ImmutableArray<MethodInstanceModel> Functions { get; init; } = [];

        // The method a direct call this value is the result of called, for an await of it.
        public MethodInstanceModel? DirectCallee { get; init; }

        // What the instruction that pushed the value declares it to be, where that bounds a load from it: an array of
        // references (a local's, an argument's, a field's, a call's result, a cast, a new array) bounds its elements,
        // an address of a reference (also an element's address) what a load through it reads. The graph takes a
        // node's declared type as its bound the same way.
        public CliTypeIdentity? Declared { get; init; }

        // A field's address: the fields an offset from it may reach.
        public FlowContainer? Container { get; init; }

        // The value type an address of a local, argument or field names.
        public CliTypeIdentity? Location { get; init; }

        // A pointer or native integer, which may hold an address of anything: a value type read or written through it
        // is viewed there as that type.
        public bool Raw { get; init; }

        // The element type an address's static type names (a by-reference parameter's, local's or call result's): a
        // value type read or written through an address that names another (one Unsafe.As re-typed, then kept in a
        // by-reference variable or passed to an inlined Unsafe.ReadUnaligned) is viewed there, as is the one it names.
        public CliTypeIdentity? Pointee { get; init; }

        // A by-reference variable whose element the flow does not follow (a ref int, a ref struct): an offset of what
        // it is given may reach the neighbors of the locations assigned to it.
        public FlowNodeKey? LocationVariable { get; init; }

        // Where an address, pointer or native integer points (AddressUses): none for memory the body does not name.
        public ImmutableArray<AddressOrigin> Origins { get; init; } = [];

        public static Slot Of(FlowSource source) => new([source]);

        public static Slot Top(CliTypeIdentity? bound, string cause) => Of(new FlowSource.Top(FlowBound.Of(bound, cause)));
    }

    private sealed class Run(ReceiverFlowSummarizer owner, ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded)
    {
        private readonly List<FlowEdge> _edges = [];
        // The types with explicit layout whose fields the body names.
        private readonly HashSet<CliTypeIdentity> _placed = [];
        // The reference fields that share an address in one of them.
        private readonly HashSet<FlowNodeKey> _shared = [];
        private readonly List<FlowSite> _sites = [];
        private readonly List<MethodInstanceModel> _reached = [];
        private readonly List<MethodInstanceModel> _addressEscapes = [];
        private readonly List<(int, FlowSite)> _guardedSites = [];
        private readonly List<(int, MethodInstanceModel)> _guardedReached = [];
        private readonly List<(int, MethodInstanceModel)> _guardedEscapes = [];
        // The group of the instruction being run, or -1 outside every guarded region.
        private int _group = -1;
        private readonly List<(CliTypeIdentity, FlowNodeKey)> _reinterpretations = [];
        private readonly List<CliTypeIdentity> _views = [];
        private readonly List<CliTypeIdentity> _allocated = [];
        private readonly List<(FlowNodeKey, FlowContainer?)> _offsets = [];
        private readonly List<(FlowNodeKey, FlowNodeKey, FlowContainer?)> _locations = [];
        private readonly List<Slot> _stack = [];
        private readonly string _caller = body.Method.CanonicalName;
        private CliTypeIdentity? _constrained;
        // An instruction whose stack effect is not known ran: no slot below the next validated height is known.
        private bool _unknownEffect;
        // For each load of a local followed store by store, the stores it reads; locals whose address the method takes
        // (and every local of a method too large) are followed by slot.
        private IReadOnlyDictionary<int, ImmutableArray<int>>? _reaching;
        private HashSet<int> _followed = [];
        private readonly AddressUses _addresses = new();
        private readonly HashSet<int> _droppedLoads = owner._droppedLoads.Find(body.Body.Instructions);
        // Locals and parameters that hold addresses, pointers or native integers and whose own address the method
        // does not take: what each holds is what is stored into it (a parameter's first store is its declared type's).
        private readonly HashSet<int> _addressLocals = [];
        private readonly HashSet<int> _addressParameters = [];

        internal ReceiverFlowSummary Summarize()
        {
            var graph = body.ControlFlow.Graph;
            var addressed = new HashSet<int>();
            var addressedParameters = new HashSet<int>();
            foreach (var instruction in body.Body.Instructions)
            {
                if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
                {
                    addressed.Add(local);
                    // The address of a ref local lets code the analysis does not follow point it elsewhere: its reads
                    // may see anything of its element type.
                    if (FlowReferents.ReferenceElement(LocalType(local)) is { } element)
                        Seed(FlowNodeKey.ReferentRead(ReferentVariable.Local, _caller, local), element, "address of a ref local taken");
                }
                else if (instruction is { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } })
                {
                    addressedParameters.Add(argument);
                    if (FlowReferents.ReferenceElement(ParameterType(argument)) is { } element)
                    {
                        Seed(FlowNodeKey.ReferentRead(ReferentVariable.Parameter, _caller, argument), element,
                            "address of a by-reference parameter taken");
                    }
                }
            }
            for (var local = 0; local < body.Body.LocalSignatureTypes.Length; local++)
            {
                if (!addressed.Contains(local) && IsReference(body.Body.LocalSignatureTypes[local])) _followed.Add(local);
                if (!addressed.Contains(local) && HoldsAddress(body.Body.LocalSignatureTypes[local])) _addressLocals.Add(local);
            }
            for (var argument = 0; argument < ParameterCount(); argument++)
            {
                if (addressedParameters.Contains(argument) || !HoldsAddress(AddressType(argument))) continue;
                _addressParameters.Add(argument);
                _addresses.Store(new(AddressVariableKind.Parameter, argument), Declared(AddressType(argument)));
            }
            _reaching = _followed.Count == 0 ? null : owner._reachingStores.Resolve(graph, _followed);
            if (_reaching is null) _followed = [];
            var entries = body.ControlFlow.InstructionEntryStacks;
            var joined = new HashSet<int>();
            var linked = new HashSet<int>();
            foreach (var block in graph.Blocks)
            {
                // A block no path from the entry or a handler reaches has no entry stack: it never runs, and the
                // closure reaches nothing it names (UnreachableCodeEraser).
                if (block.Instructions.IsEmpty ||
                    !entries.TryGetValue(block.Instructions[0].Offset, out var entry))
                {
                    continue;
                }
                _stack.Clear();
                _constrained = null;
                _unknownEffect = false;
                var handlerEntry = entry.Length > 0 && graph.HandlerEntries.Contains(block.Index);
                for (var slot = 0; slot < entry.Length; slot++)
                {
                    var key = new FlowNodeKey(FlowNodeKind.StackEntry, _caller, block.Index, slot);
                    if (entry[slot] == CliValueKind.ManagedReference)
                    {
                        if (handlerEntry) Seed(key, null, "exception handler entry");
                        _stack.Add(Slot.Of(new FlowSource.Node(key, [])));
                    }
                    else if (entry[slot] == CliValueKind.ManagedAddress)
                    {
                        // An address a predecessor leaves (an out parameter loaded before a branch and stored after
                        // it) is a by-reference variable each predecessor assigns.
                        _stack.Add(Variable(ReferentVariable.StackEntry, JoinOwner(slot), block.Index, null) with
                        {
                            Origins = _addresses.Load(Join(block.Index, slot)),
                        });
                    }
                    else
                    {
                        // A native integer at a join is a pointer, or a number, as a conversion's result is.
                        _stack.Add(entry[slot] == CliValueKind.NativeInt
                            ? Slot.Empty with { Raw = true, Origins = _addresses.Load(Join(block.Index, slot)) }
                            : Slot.Empty);
                    }
                }
                foreach (var instruction in block.Instructions)
                {
                    if (!entries.TryGetValue(instruction.Offset, out var expected)) continue;
                    Resynchronize(expected);
                    _group = guarded is not null && guarded.TryGetValue(instruction.Offset, out var group) ? group : -1;
                    Execute(instruction);
                }
                var carried = 0;
                foreach (var successor in graph.Successors[block.Index])
                {
                    var target = graph.Blocks[successor];
                    if (target.Instructions.IsEmpty ||
                        !entries.TryGetValue(target.Instructions[0].Offset, out var successorEntry))
                    {
                        continue;
                    }
                    carried = Math.Max(carried, successorEntry.Length);
                    for (var slot = 0; slot < successorEntry.Length; slot++)
                    {
                        if (successorEntry[slot] == CliValueKind.ManagedAddress)
                        {
                            if (!_unknownEffect && _stack.Count == successorEntry.Length)
                            {
                                _addresses.Store(Join(successor, slot), _stack[slot].Origins);
                                Assign(_stack[slot] with { Origins = [] }, ReferentVariable.StackEntry, JoinOwner(slot),
                                    successor, PointeeOf(_stack[slot]));
                                joined.Add(slot);
                            }
                            else
                            {
                                _addresses.Store(Join(successor, slot), []);
                                Seed(FlowNodeKey.ReferentRead(ReferentVariable.StackEntry, JoinOwner(slot), successor), null,
                                    "address at a join of unknown origin");
                            }
                            continue;
                        }
                        // A pointer or native integer a successor's entry carries holds what each predecessor leaves.
                        if (successorEntry[slot] == CliValueKind.NativeInt)
                        {
                            var known = !_unknownEffect && _stack.Count == successorEntry.Length;
                            _addresses.Store(Join(successor, slot), known ? _stack[slot].Origins : []);
                            if (known) linked.Add(slot);
                        }
                        if (successorEntry[slot] != CliValueKind.ManagedReference) continue;
                        var key = new FlowNodeKey(FlowNodeKind.StackEntry, _caller, successor, slot);
                        if (_unknownEffect) Seed(key, null, "unmodeled stack effect");
                        else if (_stack.Count == successorEntry.Length) Flow(_stack[slot], key, null);
                        else Seed(key, null, "stack height differs at a join");
                    }
                }
                // An address or function pointer a successor's entry stack carries, and that is not assigned to its
                // entry, is not followed into another block: what it points at may be written there. A value no successor
                // carries (a throw, ret, leave or endfinally empties the stack) goes nowhere.
                for (var slot = 0; slot < Math.Min(_stack.Count, carried); slot++)
                {
                    if (!joined.Contains(slot)) Escape(linked.Contains(slot) ? _stack[slot] with { Origins = [] } : _stack[slot]);
                }
                joined.Clear();
                linked.Clear();
            }
            var (views, retypings) = owner._addressUses.Resolve(_addresses);
            _views.AddRange(views);
            return new ReceiverFlowSummary(Collapsed(), [.. _sites], [.. _reached], [.. _addressEscapes],
                [.. _reinterpretations])
            {
                GuardedSites = [.. _guardedSites],
                GuardedReached = [.. _guardedReached],
                GuardedEscapes = [.. _guardedEscapes],
                Views = [.. _views.Distinct()],
                Offsets = [.. _offsets.Distinct()],
                Locations = [.. _locations.Distinct()],
                Allocated = [.. _allocated.Distinct()],
                Retypings = retypings,
            };
        }

        // A local's store or a block's entry slot fed by one node without a cast is that node: its edge and node go,
        // and what read it reads the node. Both are the method's own, so nothing outside the summary names them.
        private ImmutableArray<FlowEdge> Collapsed()
        {
            var incoming = new Dictionary<FlowNodeKey, int>();
            for (var index = 0; index < _edges.Count; index++)
            {
                if (_edges[index].Target.Kind is not (FlowNodeKind.LocalStore or FlowNodeKind.StackEntry)) continue;
                incoming[_edges[index].Target] = incoming.ContainsKey(_edges[index].Target) ? -1 : index;
            }
            var alias = new Dictionary<FlowNodeKey, FlowNodeKey>();
            foreach (var (key, index) in incoming)
            {
                if (index >= 0 && _edges[index].Source is FlowSource.Node { Casts.IsEmpty: true } source)
                    alias[key] = source.Key;
            }
            if (alias.Count == 0) return [.. _edges];
            var result = ImmutableArray.CreateBuilder<FlowEdge>(_edges.Count);
            foreach (var edge in _edges)
            {
                if (alias.ContainsKey(edge.Target) && incoming[edge.Target] >= 0 && Resolve(edge.Target, alias) != edge.Target)
                    continue;
                result.Add(edge.Source is FlowSource.Node node && alias.ContainsKey(node.Key)
                    ? edge with { Source = node with { Key = Resolve(node.Key, alias) } }
                    : edge);
            }
            return result.ToImmutable();
        }

        // The node an alias chain ends at; a chain that comes back to itself keeps its first node.
        private static FlowNodeKey Resolve(FlowNodeKey key, Dictionary<FlowNodeKey, FlowNodeKey> alias)
        {
            var seen = new HashSet<FlowNodeKey> { key };
            var current = key;
            while (alias.TryGetValue(current, out var next))
            {
                if (!seen.Add(next)) return key;
                current = next;
            }
            return current;
        }

        // The validated entry stack fixes the height where an instruction's effect was not modeled exactly.
        private void Resynchronize(ImmutableArray<CliValueKind> expected)
        {
            if (_unknownEffect)
            {
                while (_stack.Count > 0) Escape(Pop());
                _unknownEffect = false;
            }
            while (_stack.Count > expected.Length) Escape(Pop());
            while (_stack.Count < expected.Length)
            {
                _stack.Add(expected[_stack.Count] == CliValueKind.ManagedReference
                    ? Slot.Top(null, "unmodeled stack effect")
                    : Slot.Empty);
            }
        }

        private void Execute(CilInstruction instruction)
        {
            switch (instruction.Operation)
            {
                case CilOperation.Nop or CilOperation.Volatile or CilOperation.Readonly or CilOperation.Unaligned or
                    CilOperation.Break:
                    return;
                case CilOperation.Constrained:
                    _constrained = TypeOf(instruction);
                    return;
                case CilOperation.LoadNull:
                    Push(Slot.Empty with { Origins = Constant });
                    return;
                case CilOperation.DefaultValue:
                    Push(Slot.Empty);
                    return;
                case CilOperation.LoadString:
                    Push(Slot.Of(new FlowSource.Object(new FlowObject.Exact(String))));
                    return;
                case CilOperation.LoadArgument when instruction.Operand is CilOperand.Index { Value: var argument }:
                    Push(FlowReferents.ReferenceElement(ParameterType(argument)) is { } parameterElement
                        ? Variable(ReferentVariable.Parameter, _caller, argument, parameterElement)
                        : Pointing(Located(RawIf(Load(Parameter(argument), ParameterType(argument)), ParameterType(argument)),
                            ParameterType(argument), ReferentVariable.Parameter, _caller, argument), ParameterType(argument)) with
                        {
                            Origins = _addressParameters.Contains(argument)
                                ? _addresses.Load(new(AddressVariableKind.Parameter, argument))
                                : Declared(AddressType(argument)),
                        });
                    return;
                case CilOperation.LoadArgumentAddress when instruction.Operand is CilOperand.Index { Value: var argument }:
                    // A by-reference parameter's own address (seeded in the pre-pass) is not followed.
                    Push(FlowReferents.ReferenceElement(ParameterType(argument)) is not null ? Slot.Empty
                        : AddressOf(Parameter(argument), ParameterType(argument)));
                    return;
                case CilOperation.StoreArgument when instruction.Operand is CilOperand.Index { Value: var argument }:
                    if (FlowReferents.ReferenceElement(ParameterType(argument)) is { } assigned)
                        Assign(Pop(), ReferentVariable.Parameter, _caller, argument, assigned);
                    else
                        Flow(Locate(Stored(_addressParameters.Contains(argument), new(AddressVariableKind.Parameter, argument),
                            ParameterType(argument)), ParameterType(argument), ReferentVariable.Parameter, _caller, argument),
                            Parameter(argument), ParameterType(argument));
                    return;
                case CilOperation.LoadLocal when instruction.Operand is CilOperand.Index { Value: var local } &&
                    FlowReferents.ReferenceElement(LocalType(local)) is { } localElement:
                    Push(Variable(ReferentVariable.Local, _caller, local, localElement));
                    return;
                case CilOperation.LoadLocalAddress when instruction.Operand is CilOperand.Index { Value: var local } &&
                    FlowReferents.ReferenceElement(LocalType(local)) is not null:
                    // A ref local's own address (seeded in the pre-pass) is not followed.
                    Push(Slot.Empty);
                    return;
                case CilOperation.StoreLocal when instruction.Operand is CilOperand.Index { Value: var local } &&
                    FlowReferents.ReferenceElement(LocalType(local)) is { } storedElement:
                    Assign(Pop(), ReferentVariable.Local, _caller, local, storedElement);
                    return;
                case CilOperation.LoadLocal when instruction.Operand is CilOperand.Index { Value: var local }:
                    if (_followed.Contains(local) && _reaching!.TryGetValue(instruction.Offset, out var stores))
                    {
                        Push(new Slot([.. stores.Select(store => (FlowSource)new FlowSource.Node(
                            new FlowNodeKey(FlowNodeKind.LocalStore, _caller, store, local), []))])
                        {
                            Declared = Declaring(LocalType(local)),
                        });
                        return;
                    }
                    Push(Pointing(Located(RawIf(Load(Local(local), LocalType(local)), LocalType(local)), LocalType(local),
                        ReferentVariable.Local, _caller, local), LocalType(local)) with
                    {
                        Origins = _addressLocals.Contains(local)
                            ? _addresses.Load(new(AddressVariableKind.Local, local))
                            : Declared(LocalType(local)),
                    });
                    return;
                case CilOperation.LoadLocalAddress when instruction.Operand is CilOperand.Index { Value: var local }:
                    Push(AddressOf(Local(local), LocalType(local)));
                    return;
                case CilOperation.StoreLocal when instruction.Operand is CilOperand.Index { Value: var local }:
                    Flow(Locate(Stored(_addressLocals.Contains(local), new(AddressVariableKind.Local, local), LocalType(local)),
                        LocalType(local), ReferentVariable.Local, _caller, local),
                        _followed.Contains(local)
                        ? new FlowNodeKey(FlowNodeKind.LocalStore, _caller, instruction.Offset, local)
                        : Local(local), LocalType(local));
                    return;
                case CilOperation.Duplicate:
                    Push(_stack[^1]);
                    return;
                // A value dropped is no use of what it points at.
                case CilOperation.Pop:
                    Take();
                    return;
                case CilOperation.LoadField:
                    FieldAccess(Pop(), instruction.Operand, read: true, write: false);
                    Push(LoadField(instruction.Operand));
                    return;
                case CilOperation.LoadStaticField:
                    Push(LoadField(instruction.Operand));
                    return;
                case CilOperation.StoreField:
                    {
                        var value = Pop();
                        FieldAccess(Pop(), instruction.Operand, read: false, write: true);
                        StoreField(instruction.Operand, value);
                        return;
                    }
                case CilOperation.StoreStaticField:
                    StoreField(instruction.Operand, Pop());
                    return;
                // The field's address may be read and written through.
                case CilOperation.LoadFieldAddress:
                    FieldAccess(Pop(), instruction.Operand, read: true, write: true);
                    Push(FieldAddress(instruction.Operand));
                    return;
                case CilOperation.LoadStaticFieldAddress:
                    Push(FieldAddress(instruction.Operand));
                    return;
                case CilOperation.LoadObject:
                    {
                        var address = Pop();
                        var type = TypeOf(instruction);
                        View(address, type);
                        Push(type is not null && !IsReference(type) ? RawIf(Slot.Empty, type) : LoadThrough(address, type));
                        if (!_droppedLoads.Contains(instruction.Offset)) Accessed(address, type, write: false);
                        return;
                    }
                // A constrained GetType (Guard.MustBeValueType's value.GetType() on a T) takes the value's address
                // and reads the value there as the constrained type: the address goes nowhere else.
                case CilOperation.GetObjectType when instruction.Operand is CilOperand.TypeIdentity { Value: var constrained }:
                    Accessed(Take(), constrained, write: false);
                    Push(Slot.Top(owner._reflectionObjects.Of(instruction.Operation), $"unmodeled {instruction.Operation}"));
                    return;
                // Array elements have no nodes: an element, or a load through an element's address, is what the
                // array's declared type holds.
                case CilOperation.LoadArrayElementReference:
                    {
                        Escape(Pop());
                        var array = Pop();
                        Escape(array);
                        Push(Bounded(null, ElementOf(array), "array element"));
                        return;
                    }
                case CilOperation.LoadArrayElementAddress when TypeOf(instruction) is { } element:
                    Escape(Pop());
                    Escape(Pop());
                    Push(Slot.Empty with
                    {
                        Declared = Declaring(CliTypeIdentity.ManagedByReference(element)),
                        Origins = Declared(CliTypeIdentity.ManagedByReference(element)),
                    });
                    return;
                case CilOperation.StoreObject:
                    {
                        var value = Pop();
                        var address = Pop();
                        var type = TypeOf(instruction);
                        View(address, type);
                        StoreThrough(address, value, type);
                        Accessed(address, type, write: true);
                        return;
                    }
                case CilOperation.CopyObject:
                    {
                        var source = Take();
                        var destination = Take();
                        var type = TypeOf(instruction);
                        View(source, type);
                        View(destination, type);
                        _addresses.Moved(destination.Origins, source.Origins);
                        if (type is not null && IsReference(type)) CopyReference(destination, source, type);
                        return;
                    }
                // Clearing memory moves no reference into it.
                case CilOperation.InitializeObject:
                    Take();
                    return;
                case CilOperation.CopyBlock:
                    {
                        Take();
                        var source = Take();
                        var destination = Take();
                        _addresses.Moved(destination.Origins, source.Origins);
                        Escape(source with { Origins = [] });
                        Escape(destination with { Origins = [] });
                        return;
                    }
                case CilOperation.InitializeBlock:
                    Take();
                    Take();
                    Escape(Take() with { Origins = [] });
                    return;
                case CilOperation.CompareExchange:
                    {
                        var comparand = Pop();
                        var value = Pop();
                        var address = Pop();
                        Escape(comparand);
                        if (address.Address is { } node)
                        {
                            Flow(value, node, null);
                            Push(ReadThrough(address));
                        }
                        else
                        {
                            Escape(value);
                            Push(Slot.Top(null, "compare-exchange through an address of unknown origin"));
                        }
                        return;
                    }
                case CilOperation.Call or CilOperation.CallVirtual:
                    Call(instruction);
                    return;
                // An address turned into an integer is still that address: a load or store through it is followed, a
                // comparison consumes it, and any other use escapes it as before. A value type's address turned into a
                // pointer may be viewed as another type, and a field's may be offset to its neighbors.
                case CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.ConvertInt32 or
                    CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned
                    when _stack.Count > 0 && _stack[^1].Address is { } converted:
                    if (_stack[^1].Location is { } location) _views.Add(location);
                    if (_stack[^1].Container is { } container) _offsets.Add((converted, container));
                    _stack[^1] = _stack[^1] with { Raw = true };
                    return;
                // A comparison or a conditional branch reads its operands' values and lets none of them escape: an
                // address compared to null or to another is not written through.
                case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
                    CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
                    CilOperation.CompareLessThanUnsigned:
                    Take();
                    Take();
                    Push(Slot.Empty);
                    return;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                    Take();
                    return;
                case CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
                    CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
                    CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
                    CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
                    CilOperation.BranchIfLessThanOrEqualUnsigned:
                    Take();
                    Take();
                    return;
                case CilOperation.NewObject:
                    NewObject(instruction);
                    return;
                case CilOperation.LoadFunction:
                    if (owner._calls.Resolve(instruction) is { } function)
                    {
                        // A view called through the function's address is a call site the summarizer does not see:
                        // its struct is viewed here, as the engine views a reached Unsafe method's.
                        if (owner._addressCalls.Classify(function) is { Kind: AddressCallKind.View, Type: { } viewed }) _views.Add(viewed);
                        Push(Slot.Empty with { Functions = [function] });
                        return;
                    }
                    break;
                // A virtual function's address names the override its receiver picks, which the closure may not have
                // resolved yet: a delegate made from it has a target the engine does not follow, and every such
                // target is a callable the engine treats as a boundary.
                case CilOperation.LoadVirtualFunction:
                    Pop();
                    Push(Slot.Empty);
                    return;
                case CilOperation.CastClass or CilOperation.IsInstance when TypeOf(instruction) is { } castType:
                    Push(WithDeclared(Cast(Pop(), castType), castType));
                    return;
                case CilOperation.UnboxAny when TypeOf(instruction) is { } unboxed:
                    {
                        var value = Pop();
                        Push(IsReference(unboxed) ? Cast(value, unboxed) : Slot.Empty);
                        return;
                    }
                case CilOperation.Box when TypeOf(instruction) is { } boxed:
                    {
                        var value = Pop();
                        // A box of a reference type leaves the reference; a boxed Nullable<T> is a boxed T (or null).
                        if (IsReference(boxed))
                        {
                            Push(value);
                            return;
                        }
                        if (boxed is { Shape: CliTypeShape.GenericInstantiation, ElementType.FullName: "System.Nullable`1" } &&
                            boxed.TypeArguments.Length == 1)
                        {
                            boxed = boxed.TypeArguments[0];
                        }
                        _allocated.Add(boxed);
                        // A boxed pointer or number is stored where the body does not follow it.
                        _addresses.Escaped(value.Origins, null);
                        Push(Slot.Of(new FlowSource.Object(new FlowObject.Exact(boxed))));
                        return;
                    }
                case CilOperation.NewArray when TypeOf(instruction) is { } element:
                    {
                        Pop();
                        var array = CliTypeIdentity.SzArray(element);
                        _allocated.Add(array);
                        Push(Slot.Of(new FlowSource.Object(new FlowObject.Exact(array))) with { Declared = Declaring(array) });
                        return;
                    }
                case CilOperation.Return:
                    // A runtime-async method returning a task without a value has nothing on the stack at its ret.
                    if (body.Method.Signature.ReturnType != CliValueKind.Void && _stack.Count > 0)
                    {
                        var value = Pop();
                        var returned = body.Method.Signature.ReturnSignatureType;
                        if (body.Method.Definition.IsRuntimeAsync)
                            Flow(value, new FlowNodeKey(FlowNodeKind.AsyncReturn, _caller), null);
                        else if (IsReference(returned))
                            Flow(value, new FlowNodeKey(FlowNodeKind.Return, _caller), returned);
                        else if (FlowReferents.ReferenceElement(returned) is { } returnedElement)
                            Assign(value, ReferentVariable.Return, _caller, 0, returnedElement);
                        else
                            Escape(Locate(Viewed(value, returned), returned, ReferentVariable.Return, _caller, 0), returned);
                    }
                    return;
            }
            Unmodeled(instruction);
        }

        // Pops what the instruction consumes and pushes values the analysis does not follow.
        private void Unmodeled(CilInstruction instruction)
        {
            if ((CilStackEffects.Of(instruction) ?? ControlEffect(instruction.Operation)) is not { } effect)
            {
                _unknownEffect = true;
                return;
            }
            var (pops, pushes) = effect;
            // Arithmetic on an address or pointer, or a conversion to a native integer, gives a pointer.
            var raw = instruction.Operation is CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt;
            // Arithmetic, conversions and selects read no memory: what they give points where their operands did (an
            // offset, an aligned address, a pointer turned into a number and back).
            var links = Links(instruction.Operation);
            var origins = instruction.Operation is CilOperation.LoadInt32 or CilOperation.LoadInt64
                ? Constant
                : ImmutableArray<AddressOrigin>.Empty;
            // A by-reference variable of a value the flow does not follow, turned into an integer or offset, may reach
            // its locations' neighbors.
            var offsets = instruction.Operation is CilOperation.Add or CilOperation.Subtract or
                CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.ConvertInt32 or
                CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned;
            Slot? offsetAddress = null;
            var addresses = 0;
            for (var index = 0; index < pops && _stack.Count > 0; index++)
            {
                var popped = links ? Take() : Pop();
                if (links)
                {
                    origins = origins.AddRange(popped.Origins);
                    popped = popped with { Origins = [] };
                }
                raw |= popped.Raw || popped.Address is not null;
                if (popped.Address is not null && ++addresses == 1 && popped.ReferenceAddress) offsetAddress = popped;
                if (offsets && popped.LocationVariable is { } variable) _offsets.Add((variable, null));
                Escape(popped);
            }
            // Arithmetic other than a conversion or select may move an address off the boundaries of the values it
            // points into (a byte offset, an alignment mask).
            if (links && Shifts(instruction.Operation) && origins.Any(static origin => origin is not AddressOrigin.Constant))
                origins = _addresses.Offset(null, origins);
            // An address of references plus or minus a number (Unsafe.Subtract's and SubtractByteOffset's bodies) is an
            // address of the same locations' neighbors, which share what they hold once it escapes as an offset: what
            // is read or stored through it is what they hold, as for Unsafe.Add's result.
            if (instruction.Operation is CilOperation.Add or CilOperation.Subtract && addresses == 1 &&
                offsetAddress is { } address)
            {
                Push(address with { Raw = true, Origins = origins });
                return;
            }
            // An element load pushes a value of its operand's type. A token pushes a handle; a type or member
            // materialization pushes one of the runtime's reflection objects, which its operand does not bound but its
            // kind does: a call on a Type object takes Type's overrides, not every type's.
            var bound = instruction.Operation is CilOperation.LoadArrayElement or CilOperation.LoadRectangularArrayElement &&
                instruction.Operand is CilOperand.TypeIdentity { Value: var type } && IsReference(type)
                    ? type
                    : owner._reflectionObjects.Of(instruction.Operation);
            for (var index = 0; index < pushes; index++)
                Push(Slot.Top(bound, $"unmodeled {instruction.Operation}") with { Raw = raw, Origins = origins });
        }

        private static bool Links(CilOperation operation) => operation is CilOperation.Add or CilOperation.Subtract or
            CilOperation.Multiply or CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor or
            CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned or
            CilOperation.Negate or CilOperation.OnesComplement or CilOperation.AddChecked or
            CilOperation.AddCheckedUnsigned or CilOperation.SubtractChecked or CilOperation.SubtractCheckedUnsigned or
            CilOperation.MultiplyChecked or CilOperation.MultiplyCheckedUnsigned or CilOperation.Divide or
            CilOperation.DivideUnsigned or CilOperation.Remainder or CilOperation.RemainderUnsigned or
            CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
            CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
            CilOperation.ConvertNumeric or CilOperation.Select;

        private static bool Shifts(CilOperation operation) => operation is not (CilOperation.ConvertInt32 or
            CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned or
            CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.ConvertNumeric or
            CilOperation.Select);

        // What the stack effect table leaves out of the instructions that end a block: the unconditional branches and the
        // others (a leave empties the stack, as the validated height of what follows says; Execute pops a conditional
        // branch's operands itself).
        private static (int Pops, int Pushes)? ControlEffect(CilOperation operation) => operation switch
        {
            CilOperation.Branch or CilOperation.Leave or CilOperation.EndFinally or CilOperation.Rethrow => (0, 0),
            CilOperation.Throw or CilOperation.EndFilter => (1, 0),
            _ => null,
        };

        private void Call(CilInstruction instruction)
        {
            if (owner._calls.Resolve(instruction) is not { } callee)
            {
                Unmodeled(instruction);
                return;
            }
            var constrained = _constrained;
            _constrained = null;
            var count = callee.Signature.ParameterTypes.Length;
            var hasThis = !callee.Definition.IsStatic;
            var arguments = new Slot[count];
            for (var index = count - 1; index >= 0; index--) arguments[index] = Take();
            var receiver = hasThis ? Pop() : null;
            if (receiver is not null && constrained is not null) receiver = ThroughAddress(receiver, constrained);
            var (returnedOrigins, addressModeled) = Addressed(callee, arguments);
            var returned = callee.Signature.ReturnSignatureType;
            var returnsReference = IsReference(returned);
            var key = owner._siteKeys.Build(_caller, instruction.Offset);
            var result = new FlowNodeKey(FlowNodeKind.Result, _caller, instruction.Offset);
            if (owner._isDispatchSite(key) && receiver is not null)
            {
                // A callee that is not virtual, or is final, is the call's one target whatever reaches it: the dispatch
                // gate does not hold it and the closure compiles it at once, so the flow reaches it too, even when nothing
                // but null reaches the receiver (MemoryExtensions.Trim(span, null) and string.Equals(string)). Its this
                // and arguments still come only from the receivers that reach the site.
                if (!callee.Definition.IsVirtual || callee.Definition.IsFinal) Reached(callee);
                Site(FlowSiteKind.Dispatch, key, callee, receiver, arguments, returnsReference ? result : null);
                // A query dispatched on a run-time Type (MemberInfo.GetCustomAttributes(Type, bool) reaches RuntimeType's)
                // is answered after the flow as a direct one is: its result is also a top bounded by its return type.
                if (returnsReference && AnsweredAfterTheFlow(callee)) Seed(result, returned, AnsweredLaterCause);
                PushResult(returnsReference, result, returned);
                return;
            }
            if (hasThis && receiver is not null && callee.Definition.Name == "Invoke" &&
                owner._delegates.Recognize(callee.DeclaringType))
            {
                Site(FlowSiteKind.DelegateInvoke, key, callee, receiver, arguments, returnsReference ? result : null);
                PushResult(returnsReference, result, returned);
                return;
            }
            // A call whose result the analysis models still runs its callee's body where the program has one
            // (Delegate.Remove calls RemoveImpl on its source): its arguments reach the callee's parameters and the
            // callee is followed, and only the result is the modeled one.
            var modeled = addressModeled ?? Intrinsic(callee, receiver, arguments, result, returned);
            if (receiver is not null && !callee.DeclaringType.IsValueType)
                Flow(receiver, new FlowNodeKey(FlowNodeKind.Parameter, callee.CanonicalName, 0), callee.DeclaringType);
            else if (receiver is not null)
                Escape(receiver, CliTypeIdentity.ManagedByReference(callee.DeclaringType));
            var first = hasThis ? 1 : 0;
            for (var index = 0; index < count; index++)
            {
                var type = callee.Signature.ParameterSignatureTypes[index];
                if (IsReference(type))
                    Flow(arguments[index], new FlowNodeKey(FlowNodeKind.Parameter, callee.CanonicalName, index + first), type);
                else if (FlowReferents.ReferenceElement(type) is { } element)
                    Assign(arguments[index], ReferentVariable.Parameter, callee.CanonicalName, index + first, element);
                else
                {
                    Escape(Locate(Viewed(arguments[index], type), type, ReferentVariable.Parameter, callee.CanonicalName,
                        index + first), type);
                }
            }
            Reached(callee);
            if (modeled is { } value)
            {
                Push(value);
                return;
            }
            if (returnsReference && AnsweredAfterTheFlow(callee))
            {
                Push(WithDeclared(Slot.Of(new FlowSource.Top(AnsweredLater(returned))), returned));
                return;
            }
            // A void call pushes nothing. A pushed slot was resynchronized away at the block's next instruction, but
            // a block ending in a void call carried it into its successor: the heights differed at the join and the
            // successor's entry values lost their receivers.
            if (callee.Signature.ReturnType == CliValueKind.Void) return;
            if (FlowReferents.ReferenceElement(returned) is { } referent)
            {
                Push(Variable(ReferentVariable.Return, callee.CanonicalName, 0, referent));
                return;
            }
            var pushed = returnsReference
                ? Slot.Of(new FlowSource.Node(new FlowNodeKey(FlowNodeKind.Return, callee.CanonicalName), [])) with
                {
                    DirectCallee = callee,
                }
                : callee.Definition.IsRuntimeAsync ? Slot.Empty with { DirectCallee = callee }
                : Located(Slot.Empty, returned, ReferentVariable.Return, callee.CanonicalName, 0) with
                {
                    Origins = returnedOrigins ?? Declared(returned),
                };
            // Unsafe's results are what the caller claims (Unsafe.As, AsRef), not what was stored: no declared type.
            Push(Pointing(RawIf(callee.DeclaringType.CoreLibFullName == "System.Runtime.CompilerServices.Unsafe" ? pushed
                : WithDeclared(pushed, returned), returned), returned));
        }

        // Calls whose flow the analysis models instead of their bodies: the object's type does not change through
        // Unsafe.As or MemberwiseClone; Combine's result invokes both operands' targets; an await of a runtime-async
        // call gives that method's returned T.
        private Slot? Intrinsic(MethodInstanceModel callee, Slot? receiver, Slot[] arguments, FlowNodeKey result,
            CliTypeIdentity returned)
        {
            // Object's identity is the primitive one, which has no full name.
            var declaring = callee.DeclaringType.CanonicalName == "primitive:object" ? "System.Object"
                : callee.DeclaringType.CoreLibFullName;
            var name = callee.Definition.Name;
            switch (declaring, name, arguments.Length)
            {
                case ("System.Runtime.CompilerServices.Unsafe", "As", 1) when callee.MethodArguments.Length == 1 &&
                    IsReference(callee.Signature.ParameterSignatureTypes[0]):
                    Flow(arguments[0], result, returned);
                    _reinterpretations.Add((callee.MethodArguments[0], result));
                    return Slot.Of(new FlowSource.Node(result, []));
                case ("System.Object", "MemberwiseClone", 0) when receiver is not null:
                    Flow(receiver, result, null);
                    return Slot.Of(new FlowSource.Node(result, []));
                case ("System.Delegate", "Combine", 2):
                case ("System.Delegate", "Remove", 2):
                case ("System.Delegate", "RemoveAll", 2):
                    Flow(arguments[0], result, returned);
                    if (name == "Combine") Flow(arguments[1], result, returned);
                    else Escape(arguments[1]);
                    return Slot.Of(new FlowSource.Node(result, []));
                case ("System.Runtime.CompilerServices.AsyncHelpers", "Await", 1):
                    if (!IsReference(returned))
                    {
                        Escape(arguments[0]);
                        return Slot.Empty;
                    }
                    if (arguments[0].DirectCallee is { Definition.IsRuntimeAsync: true } awaited)
                    {
                        Reached(awaited);
                        return Slot.Of(new FlowSource.Node(new FlowNodeKey(FlowNodeKind.AsyncReturn,
                            awaited.CanonicalName), []));
                    }
                    Escape(arguments[0]);
                    return Slot.Top(returned, "await of a task the analysis does not follow");
                default:
                    return null;
            }
        }

        // A method the body calls or makes a delegate to, held with its group where a comparison guards the call.
        private void Reached(MethodInstanceModel method)
        {
            if (_group < 0) _reached.Add(method);
            else _guardedReached.Add((_group, method));
        }

        private void Site(FlowSiteKind kind, string key, MethodInstanceModel callee, Slot receiver, Slot[] arguments,
            FlowNodeKey? result)
        {
            Flow(receiver, new FlowNodeKey(FlowNodeKind.Receiver, key), callee.DeclaringType);
            for (var index = 0; index < arguments.Length; index++)
            {
                var type = callee.Signature.ParameterSignatureTypes[index];
                if (IsReference(type)) Flow(arguments[index], new FlowNodeKey(FlowNodeKind.Argument, key, index), type);
                else if (FlowReferents.ReferenceElement(type) is { } element)
                    Assign(arguments[index], ReferentVariable.SiteArgument, key, index, element);
                else Escape(Locate(Viewed(arguments[index], type), type, ReferentVariable.SiteArgument, key, index), type);
            }
            var site = new FlowSite(kind, key, callee, arguments.Length, result);
            if (_group < 0) _sites.Add(site);
            else _guardedSites.Add((_group, site));
        }

        private void NewObject(CilInstruction instruction)
        {
            if (owner._calls.Resolve(instruction) is not { } constructor)
            {
                Unmodeled(instruction);
                return;
            }
            var count = constructor.Signature.ParameterTypes.Length;
            var arguments = new Slot[count];
            for (var index = count - 1; index >= 0; index--) arguments[index] = Pop();
            var type = constructor.DeclaringType;
            if (owner._delegates.Recognize(type) && count == 2 && !arguments[1].Functions.IsDefaultOrEmpty)
            {
                var objects = ImmutableArray.CreateBuilder<FlowSource>(arguments[1].Functions.Length);
                foreach (var target in arguments[1].Functions)
                {
                    objects.Add(new FlowSource.Object(new FlowObject.Delegate(type, target)));
                    // The delegate passes its bound object as the target's this, or as a closed static's first
                    // argument (an open static's is null, which adds nothing).
                    var boundType = !target.Definition.IsStatic ? target.DeclaringType
                        : target.Signature.ParameterSignatureTypes.FirstOrDefault();
                    if (boundType is not null && IsReference(boundType))
                        Flow(arguments[0], new FlowNodeKey(FlowNodeKind.Parameter, target.CanonicalName, 0), boundType);
                    Reached(target);
                }
                Push(new Slot(objects.MoveToImmutable()));
                return;
            }
            for (var index = 0; index < count; index++)
            {
                var parameter = constructor.Signature.ParameterSignatureTypes[index];
                if (IsReference(parameter))
                {
                    Flow(arguments[index], new FlowNodeKey(FlowNodeKind.Parameter, constructor.CanonicalName, index + 1),
                        parameter);
                }
                else if (FlowReferents.ReferenceElement(parameter) is { } element)
                {
                    Assign(arguments[index], ReferentVariable.Parameter, constructor.CanonicalName, index + 1, element);
                }
                else
                {
                    Escape(Locate(Viewed(arguments[index], parameter), parameter, ReferentVariable.Parameter,
                        constructor.CanonicalName, index + 1), parameter);
                }
            }
            Reached(constructor);
            if (type.IsValueType)
            {
                Push(Slot.Empty);
                return;
            }
            var created = new FlowSource.Object(new FlowObject.Exact(type));
            _edges.Add(new(created, new FlowNodeKey(FlowNodeKind.Parameter, constructor.CanonicalName, 0), type));
            Push(Slot.Of(created));
        }

        // An attribute query on a Type known only at run time is answered after the flow, by a switch over the program's
        // run-time types that builds the attributes and their array (RuntimeTypeAttributeQueryReducer); the flow reads
        // only the query's fallback body, which throws. What the call returns is a top bounded by its return type, so a
        // call on it (a foreach over GetCustomAttributes<T> dispatching GetEnumerator) takes every target the bound
        // admits once the answer constructs the array, instead of none.
        // So is a Type.GetMethod, GetProperty or GetField on typeof(X) whose arguments are constants
        // (RuntimeTypeMethodLookupReducer): its MethodInfo, PropertyInfo or FieldInfo is a descriptor the flow does not
        // see either.
        private const string AnsweredLaterCause = "reflection query answered after the flow";

        private static bool AnsweredAfterTheFlow(MethodInstanceModel callee) =>
            AttributeQueryApis.IsQuery(callee) || MethodLookups.MethodLookupApis.IsLookup(callee);

        private static FlowBound AnsweredLater(CliTypeIdentity returned) => FlowBound.Of(returned, AnsweredLaterCause);

        private void PushResult(bool returnsReference, FlowNodeKey result, CliTypeIdentity returned)
        {
            if (returned.StackKind == CliValueKind.Void) return;
            Push(RawIf(WithDeclared(returnsReference ? Slot.Of(new FlowSource.Node(result, [])) : Slot.Empty, returned), returned) with
            {
                Origins = Declared(returned),
            });
        }

        // What a call does with the memory its address arguments point into (IAddressCallClassifier). The addresses it links,
        // views, accesses, moves or clears are not other uses of their memory, so their origins leave the arguments
        // before the call's flow counts the rest as uses. Gives where the address it returns points, where the call
        // tells, and its result where the summarizer models it (a reference read through an address, a view of data
        // as references).
        private (ImmutableArray<AddressOrigin>? Returned, Slot? Modeled) Addressed(MethodInstanceModel callee, Slot[] arguments)
        {
            var call = owner._addressCalls.Classify(callee);
            switch (call.Kind)
            {
                case AddressCallKind.Link:
                    return (Strip(arguments, 0), null);
                case AddressCallKind.Offset:
                    return (_addresses.Offset(call.Type, Strip(arguments, 0)), null);
                case AddressCallKind.View:
                    return (_addresses.View(call.Type!, Strip(arguments, 0)), null);
                case AddressCallKind.DataView when call.From is { } array &&
                    owner._inlineArrays.ElementField(array, call.Type!) is { } element:
                    {
                        // An inline array of references viewed as its element: the address is its field's.
                        var address = Strip(arguments, 0);
                        _addresses.Accessed(address, array, write: false);
                        _addresses.Accessed(address, array, write: true);
                        var field = ReferenceFieldAddress(element, call.Type!, new FlowContainer(array, false));
                        return (field.Origins, field);
                    }
                case AddressCallKind.DataView:
                    {
                        // The memory is read and written as the reference type: what it holds is what the data
                        // references location holds.
                        var address = Strip(arguments, 0);
                        _addresses.Accessed(address, call.Type!, write: false, throughData: true);
                        _addresses.Accessed(address, call.Type!, write: true, throughData: true);
                        _reinterpretations.Add((call.Type!, FlowNodeKey.DataReferences));
                        return (address, DataView(callee, call.Type!) with { Origins = address });
                    }
                case AddressCallKind.Read:
                    {
                        var address = arguments[0];
                        Strip(arguments, 0);
                        Accessed(address, call.Type!, write: false);
                        return (null, IsReference(call.Type!) ? LoadThrough(address, call.Type) : null);
                    }
                case AddressCallKind.Write:
                    {
                        var address = arguments[0];
                        Strip(arguments, 0);
                        Accessed(address, call.Type!, write: true);
                        if (IsReference(call.Type!)) StoreThrough(address, arguments[1], call.Type);
                        return (null, null);
                    }
                case AddressCallKind.Move:
                    _addresses.Moved(Strip(arguments, call.Destination), Strip(arguments, call.Source));
                    return (null, null);
                case AddressCallKind.Clear or AddressCallKind.Compare:
                    for (var index = 0; index < arguments.Length; index++) Strip(arguments, index);
                    return (null, null);
                default:
                    return (null, null);
            }
        }

        // An argument's origins, taken from it.
        private static ImmutableArray<AddressOrigin> Strip(Slot[] arguments, int index)
        {
            var origins = arguments[index].Origins;
            arguments[index] = arguments[index] with { Origins = [] };
            return origins;
        }

        // A top bounded by what was loaded and by what the array or address it came from declares.
        private static Slot Bounded(CliTypeIdentity? loaded, CliTypeIdentity? declared, string cause)
        {
            var bound = FlowBound.Of(loaded, cause);
            return Slot.Of(new FlowSource.Top(declared is null ? bound : bound.And(declared)));
        }

        private static CliTypeIdentity? ElementOf(Slot array) =>
            array.Declared is { Shape: CliTypeShape.SzArray, ElementType: { } element } ? element : null;

        private static CliTypeIdentity? PointeeOf(Slot address) =>
            address.Declared is { Shape: CliTypeShape.ManagedByReference, ElementType: { } pointee } ? pointee : null;

        // A view of data memory as a reference (AddressCallKind.DataView): stores through it reach the data references
        // location, and loads read that location and, as before, a top bounded by the view's type, which stands for
        // what other re-typings of the memory (a copy of a reference's bytes) may have put there.
        private static Slot DataView(MethodInstanceModel callee, CliTypeIdentity viewed)
        {
            var data = FlowNodeKey.DataReferences;
            return Slot.Empty with
            {
                Address = data,
                ReferenceAddress = true,
                Reads = [data, FlowNodeKey.ReferentRead(ReferentVariable.Return, callee.CanonicalName)],
                Declared = Declaring(CliTypeIdentity.ManagedByReference(viewed)),
                Pointee = viewed,
            };
        }

        // An address of memory the program declares as data that a reference is loaded or stored through: a pointer of
        // unknown origin, an address whose static type names a number or pointer, or a number's own address (a local's,
        // argument's or field's, turned into a pointer by &). What is stored there is the data references location's;
        // the location's own address (a view of data as a reference) is a reference address.
        private static bool IsDataAddress(Slot address) =>
            address.Address is not null
                ? !address.ReferenceAddress && address.Location is null
                : address.Raw || AddressedTypes.IsData(PointeeOf(address) ?? address.Pointee);

        // A reference loaded through an address of data: what views of data stored, and through an address of unknown
        // origin also a top bounded by the loaded type, as before. An object of another class there is viewed as the
        // loaded type.
        private Slot DataRead(Slot address, CliTypeIdentity type)
        {
            _reinterpretations.Add((type, FlowNodeKey.DataReferences));
            var stored = new FlowSource.Node(FlowNodeKey.DataReferences, []);
            return address.Address is not null ? Slot.Of(stored)
                : new Slot([.. Bounded(type, PointeeOf(address), "load through an address of unknown origin").Sources, stored]);
        }

        // A reference loaded through an address (ldobj, Unsafe.Read): what the location holds.
        private Slot LoadThrough(Slot address, CliTypeIdentity? type) =>
            type is not null && IsDataAddress(address) ? DataRead(address, type)
            : address.Address is not null ? ReadThrough(address)
            : Bounded(type, PointeeOf(address), "load through an address of unknown origin");

        // A value stored through an address (stobj, Unsafe.Write): a reference stored through an address of data
        // reaches the data references location.
        private void StoreThrough(Slot address, Slot value, CliTypeIdentity? type)
        {
            if (type is not null && IsReference(type) && IsDataAddress(address)) Flow(value, FlowNodeKey.DataReferences, null);
            else if (address.Address is { } node) Flow(value, node, PointeeOf(address));
            else Escape(value);
        }

        // A reference copied between addresses (cpobj): what the source holds reaches the destination, through the
        // data references location where either is an address of data.
        private void CopyReference(Slot destination, Slot source, CliTypeIdentity type)
        {
            if (IsDataAddress(destination) || IsDataAddress(source))
            {
                StoreThrough(destination, LoadThrough(source, type), type);
                return;
            }
            if (destination.Address is not { } node) return;
            if (source.Address is not null)
            {
                foreach (var from in ReadsOf(source)) _edges.Add(new(new FlowSource.Node(from, []), node, type));
            }
            else
            {
                Seed(node, type, "copy from an address of unknown origin");
            }
        }

        // A load or store of the type through the address, read or written there as that type.
        private void Accessed(Slot address, CliTypeIdentity? type, bool write)
        {
            if (type is not null)
                _addresses.Accessed(address.Origins, type, write, throughData: IsReference(type) && IsDataAddress(address));
        }

        // A field loaded, stored or addressed through an address reads or writes its container's memory as the
        // container.
        private void FieldAccess(Slot receiver, CilOperand operand, bool read, bool write)
        {
            var container = Field(operand)?.Container.Type;
            View(receiver, container);
            if (container is null) return;
            if (read) _addresses.Accessed(receiver.Origins, container, write: false);
            if (write) _addresses.Accessed(receiver.Origins, container, write: true);
        }

        private static Slot WithDeclared(Slot slot, CliTypeIdentity? type) =>
            Declaring(type) is { } declared ? slot with { Declared = declared } : slot;

        // The declared types a load is bounded by: an array of references or an address of one, with no generic
        // parameters left. Others are not kept, so a value of any other type costs nothing.
        private static CliTypeIdentity? Declaring(CliTypeIdentity? type) =>
            type is { Shape: CliTypeShape.SzArray or CliTypeShape.ManagedByReference, ElementType: { } element } &&
            IsReference(element) && !type.ContainsGenericParameters ? type : null;

        // A constrained call's receiver is an address: a reference type's call reads the reference there.
        private static Slot ThroughAddress(Slot receiver, CliTypeIdentity constrained)
        {
            if (!IsReference(constrained)) return Slot.Empty;
            return receiver.Address is not null
                ? ReadThrough(receiver)
                : Slot.Top(constrained, "constrained call through an address of unknown origin");
        }

        private Slot Cast(Slot value, CliTypeIdentity type)
        {
            if (!IsReference(type))
            {
                Escape(value);
                return Slot.Empty;
            }
            Escape(value);
            var sources = ImmutableArray.CreateBuilder<FlowSource>(value.Sources.Length);
            foreach (var source in value.Sources)
            {
                sources.Add(source switch
                {
                    FlowSource.Node node => node with { Casts = node.Casts.Add(type) },
                    FlowSource.Top top => new FlowSource.Top(top.Bound.And(type)),
                    // An object's type is exact: the graph filters it with the others when it applies the cast.
                    _ => new FlowSource.Node(CastNode(source), [type]),
                });
            }
            return new Slot(sources.MoveToImmutable());
        }

        // An object constant to cast goes through a node of its own, so the graph applies the type test.
        private FlowNodeKey CastNode(FlowSource source)
        {
            var key = new FlowNodeKey(FlowNodeKind.Result, _caller, -1 - _edges.Count);
            _edges.Add(new(source, key, null));
            return key;
        }

        private Slot LoadField(CilOperand operand)
        {
            if (Field(operand) is not { } field) return Slot.Empty;
            if (field.Overlaps) SeedPlaced(field.Container.Type);
            if (!IsReference(field.Type)) return RawIf(Slot.Empty, field.Type) with { Origins = Declared(field.Type) };
            if (field.Overlaps) Seed(field.Key, field.Type, "explicit-layout field");
            else if (field.RuntimeWritten) Seed(field.Key, field.Type, "field the runtime writes");
            return WithDeclared(Slot.Of(new FlowSource.Node(field.Key, [])), field.Type);
        }

        private void StoreField(CilOperand operand, Slot value)
        {
            var stored = Field(operand);
            if (stored is { Overlaps: true }) SeedPlaced(stored.Value.Container.Type);
            if (stored is { } field && IsReference(field.Type)) Flow(value, field.Key, field.Type);
            else Escape(value, stored?.Type);
        }

        private Slot FieldAddress(CilOperand operand)
        {
            if (Field(operand) is not { } field) return Slot.Empty;
            if (field.Overlaps)
            {
                SeedPlaced(field.Container.Type);
                if (!_shared.Contains(field.Key)) return Slot.Empty;
            }
            return IsReference(field.Type) ? ReferenceFieldAddress(field.Key, field.Type, field.Container)
                : Slot.Empty with
                {
                    Address = field.Key,
                    Container = field.Container,
                    Location = IsStruct(field.Type) ? field.Type : null,
                    Origins = [new AddressOrigin.Memory(new AddressMemory(field.Type))],
                };
        }

        // Reference fields an explicit layout gives one address are one location: each may hold whatever is stored through any
        // of them, an object of their type, or any object where their types differ.
        private void SeedPlaced(CliTypeIdentity type)
        {
            if (!_placed.Add(type)) return;
            foreach (var address in owner._placedReferences.Read(type))
            {
                foreach (var reference in address.References.Where(static reference => !reference.IsPointedTo))
                {
                    var node = NodeOf(reference);
                    _shared.Add(node);
                    Seed(node, address.Type ?? Object, "explicit-layout field");
                }
            }
        }

        private static FlowNodeKey NodeOf(PlacedReference reference) =>
            ReceiverFlowFieldKeys.Of(reference.Definition.Key, reference.DeclaringType);

        // The address of a field of reference type: the flow follows what is loaded and stored through it.
        private static Slot ReferenceFieldAddress(FlowNodeKey field, CliTypeIdentity type, FlowContainer container) =>
            Slot.Empty with
            {
                Address = field,
                ReferenceAddress = true,
                Declared = Declaring(CliTypeIdentity.ManagedByReference(type)),
                Container = container,
                Origins = [new AddressOrigin.Memory(new AddressMemory(type, field))],
            };

        private (FlowNodeKey Key, CliTypeIdentity Type, bool Overlaps, bool RuntimeWritten, FlowContainer Container)? Field(
            CilOperand operand)
        {
            switch (operand)
            {
                case CilOperand.FieldInstance { Value: var field }:
                    return (ReceiverFlowFieldKeys.Of(field.Definition.Key, field.DeclaringType), field.FieldType,
                        field.Definition.ExplicitOffset is not null, owner._runtimeFields.IsWritten(field.Definition),
                        new FlowContainer(field.DeclaringType, field.Definition.IsStatic));
                case CilOperand.Entity { Key: var key }:
                    {
                        var field = owner._fields.GetField(key);
                        return (ReceiverFlowFieldKeys.Of(key, null), field.SignatureType,
                            field.ExplicitOffset is not null, owner._runtimeFields.IsWritten(field),
                            new FlowContainer(owner._typeIdentities.GetTypeIdentity(field.DeclaringType), field.IsStatic));
                    }
                default:
                    return null;
            }
        }

        private CliTypeIdentity? TypeOf(CilInstruction instruction) =>
            instruction.Operand is CilOperand.TypeIdentity or CilOperand.ExactType or CilOperand.Entity
                ? owner._typeOperands.Resolve(instruction, body.Method)
                : null;

        private FlowNodeKey Parameter(int argument) => new(FlowNodeKind.Parameter, _caller, argument);

        private FlowNodeKey Local(int local) => new(FlowNodeKind.Local, _caller, local);

        private CliTypeIdentity? ParameterType(int argument)
        {
            if (!body.Method.Definition.IsStatic)
            {
                if (argument == 0) return body.Method.DeclaringType.IsValueType ? null : body.Method.DeclaringType;
                argument--;
            }
            var parameters = body.Method.Signature.ParameterSignatureTypes;
            return (uint)argument < (uint)parameters.Length ? parameters[argument] : null;
        }

        private CliTypeIdentity? LocalType(int local)
        {
            var locals = body.Body.LocalSignatureTypes;
            return (uint)local < (uint)locals.Length ? locals[local] : null;
        }

        private static Slot Load(FlowNodeKey key, CliTypeIdentity? type) =>
            WithDeclared(type is not null && IsReference(type) ? Slot.Of(new FlowSource.Node(key, [])) : Slot.Empty, type);

        private static Slot AddressOf(FlowNodeKey key, CliTypeIdentity? type) =>
            Slot.Empty with
            {
                Address = key,
                ReferenceAddress = type is not null && IsReference(type),
                Declared = type is not null && IsReference(type) ? Declaring(CliTypeIdentity.ManagedByReference(type)) : null,
                Location = IsStruct(type) ? type : null,
                Origins = type is null ? []
                    : [new AddressOrigin.Memory(IsReference(type) ? new AddressMemory(type, key) : new AddressMemory(type))],
            };

        // A by-reference variable used as a location: stores go to its Write node, loads read its Read and Write nodes
        // (its own stores, and what the locations assigned to it hold).
        private static Slot Variable(ReferentVariable variable, string owner, int index, CliTypeIdentity? element)
        {
            var write = FlowNodeKey.ReferentWrite(variable, owner, index);
            var read = FlowNodeKey.ReferentRead(variable, owner, index);
            return Slot.Empty with
            {
                Address = write,
                ReferenceAddress = true,
                Reads = [read, write],
                Declared = element is null ? null : Declaring(CliTypeIdentity.ManagedByReference(element)),
                Origins = element is null ? [] : [new AddressOrigin.Memory(new AddressMemory(element, write, read))],
            };
        }

        // A join's address variables, one per entry slot: the owner names the method and the slot.
        private string JoinOwner(int slot) => $"{_caller}#{slot}";

        // A location assigned to a by-reference variable (a call passing it, an stloc, starg or ret): what the location
        // holds is what the variable reads, and what is stored through the variable reaches the location. An address
        // the summary does not know gives the variable reads of anything of its element type; what is stored through it
        // reaches only reads of that address, which are bounded tops already.
        private void Assign(Slot location, ReferentVariable variable, string owner, int index, CliTypeIdentity? element)
        {
            var read = FlowNodeKey.ReferentRead(variable, owner, index);
            if (location.Address is { } target && location.ReferenceAddress)
            {
                var write = FlowNodeKey.ReferentWrite(variable, owner, index);
                foreach (var from in ReadsOf(location)) _edges.Add(new(new FlowSource.Node(from, []), read, element));
                _edges.Add(new(new FlowSource.Node(write, []), target, PointeeOf(location) ?? element));
                if (location.Container is not null || target.Kind == FlowNodeKind.ReferentWrite)
                    _locations.Add((write, target, location.Container));
                return;
            }
            Locate(location, FlowNodeKey.ReferentWrite(variable, owner, index));
            // The variable reads and writes the location as its element type.
            Escape(location, element is null ? null : CliTypeIdentity.ManagedByReference(element));
            var bound = FlowBound.Of(element, "by-reference variable assigned an address of unknown origin");
            if (PointeeOf(location) is { } pointee) bound = bound.And(pointee);
            _edges.Add(new(new FlowSource.Top(bound), read, element));
        }

        // What a load through a known address reads.
        private static ImmutableArray<FlowNodeKey> ReadsOf(Slot address) =>
            !address.Reads.IsDefaultOrEmpty ? address.Reads : [address.Address!.Value];

        private static Slot ReadThrough(Slot address) =>
            new([.. ReadsOf(address).Select(static node => (FlowSource)new FlowSource.Node(node, []))]);

        private void Flow(Slot value, FlowNodeKey target, CliTypeIdentity? type)
        {
            Escape(value, type);
            // A node of a value type holds no reference the flow follows (a struct's fields are nodes of their own), so
            // nothing flows into it: an unmodeled operation's bound stored into an int local was an edge that changed
            // nothing but the method's summary.
            if (type is { IsValueType: true, ContainsGenericParameters: false }) return;
            foreach (var source in value.Sources) _edges.Add(new(source, target, type));
        }

        // An address or function pointer used other than as the analysis follows: what it points at may change
        // where the analysis does not see, to anything of the type it declares (as a load through an address of
        // unknown origin is bounded by it), and the methods it names may be called with anything.
        //
        // An address leaving the body (stored to memory or a variable whose address is taken, passed, returned) may be
        // read and written there as the element of the by-reference type of its destination, or as anything where that
        // is a pointer or a number: the memory it points into is re-typed so (AddressUses).
        private void Escape(Slot value, CliTypeIdentity? destination = null)
        {
            _addresses.Escaped(value.Origins, AddressElement(destination));
            if (value.Address is { } node && value.ReferenceAddress)
            {
                Seed(node, PointeeOf(value), "address escapes");
                // Code the analysis does not follow may offset the address to the location's neighbors.
                if (value.Container is not null || node.Kind == FlowNodeKind.ReferentWrite) _offsets.Add((node, value.Container));
            }
            if (value.Functions.IsDefaultOrEmpty) return;
            if (_group < 0) _addressEscapes.AddRange(value.Functions);
            else _guardedEscapes.AddRange(value.Functions.Select(function => (_group, function)));
        }

        // A value type read or written through a pointer, or through an address whose static type names another
        // element type, is viewed there as that type (and the struct the address names, whose memory it is).
        private void View(Slot address, CliTypeIdentity? type)
        {
            if (!IsStruct(type)) return;
            if (address.Raw)
            {
                _addresses.ViewedAs(address.Origins, type!);
            }
            else if (address.Pointee is { } pointee && pointee.CanonicalName != type!.CanonicalName)
            {
                _views.Add(type);
                if (IsStruct(pointee)) _views.Add(pointee);
            }
        }

        // An address keeps the element type its by-reference type names.
        private static Slot Pointing(Slot slot, CliTypeIdentity? type)
        {
            while (type is { Shape: CliTypeShape.Modified }) type = type.ElementType;
            if (type is not { Shape: CliTypeShape.ManagedByReference, ElementType: { } element }) return slot;
            element = element.Unmodified();
            return element.ContainsGenericParameters ? slot : slot with { Pointee = element };
        }

        // A pointer given a by-reference type's place (a ref local, parameter or return) views what it points at as
        // that type's element.
        private Slot Viewed(Slot value, CliTypeIdentity? type)
        {
            if (value.Raw && type is { Shape: CliTypeShape.ManagedByReference, ElementType: { } element } && IsStruct(element))
                _addresses.ViewedAs(value.Origins, element);
            return value;
        }

        // A by-reference variable of an element the flow does not follow, used as a value: the locations assigned to it.
        private static Slot Located(Slot value, CliTypeIdentity? type, ReferentVariable variable, string owner, int index) =>
            type is { Shape: CliTypeShape.ManagedByReference }
                ? value with { LocationVariable = FlowNodeKey.ReferentWrite(variable, owner, index) }
                : value;

        // An address given a by-reference place whose element the flow does not follow: a field's (with its container),
        // or another such variable's, is a location the variable's offset may reach.
        private Slot Locate(Slot value, CliTypeIdentity? type, ReferentVariable variable, string owner, int index)
        {
            if (type is { Shape: CliTypeShape.ManagedByReference }) Locate(value, FlowNodeKey.ReferentWrite(variable, owner, index));
            return value;
        }

        private void Locate(Slot value, FlowNodeKey variable)
        {
            if (value.LocationVariable is { } other) _locations.Add((variable, other, null));
            else if (value.Address is { } address && (value.Container is not null || address.Kind == FlowNodeKind.ReferentWrite))
                _locations.Add((variable, address, value.Container));
        }

        // A value of a pointer or native integer type, or a pointer's arithmetic, may hold an address.
        private static Slot RawIf(Slot slot, CliTypeIdentity? type) =>
            type is { Shape: CliTypeShape.UnmanagedPointer } or { StackKind: CliValueKind.NativeInt, IsValueType: true }
                ? slot with { Raw = true }
                : slot;

        private void Seed(FlowNodeKey key, CliTypeIdentity? bound, string cause) =>
            _edges.Add(new(new FlowSource.Top(FlowBound.Of(bound, cause)), key, bound));

        private void Push(Slot slot) => _stack.Add(slot);

        // The top value, whose address counts as used: what the instruction does with it is not followed by origin.
        private Slot Pop()
        {
            var top = Take();
            _addresses.Used(top.Origins);
            return top;
        }

        // The top value, for an instruction that reports what it does with an address itself (a store to a variable,
        // a link, an access, a move) or does nothing with it (a comparison, a pop).
        private Slot Take()
        {
            if (_stack.Count == 0) return Slot.Top(null, "stack underflow");
            var top = _stack[^1];
            _stack.RemoveAt(_stack.Count - 1);
            return top;
        }

        // A value stored to a local or parameter of the type: one that holds addresses keeps where the value points.
        private Slot Stored(bool holdsAddresses, AddressVariable variable, CliTypeIdentity? type)
        {
            if (!holdsAddresses) return Viewed(Pop(), type);
            var value = Viewed(Take(), type);
            _addresses.Store(variable, value.Origins);
            return value with { Origins = [] };
        }

        private static AddressVariable Join(int block, int slot) => new(AddressVariableKind.Join, block, slot);

        private static readonly ImmutableArray<AddressOrigin> Constant = [AddressOrigin.Constant.Instance];

        private int ParameterCount() => body.Method.ArgumentCount;

        // The type of an argument as an address: a value type's this is the address of its value.
        private CliTypeIdentity AddressType(int argument) =>
            argument == 0 && !body.Method.Definition.IsStatic && body.Method.DeclaringType.IsValueType
                ? CliTypeIdentity.ManagedByReference(body.Method.DeclaringType)
                : ParameterType(argument)!;
    }

    // A local or parameter of a type that holds an address followed by origin: a by-reference type of an element the
    // flow does not follow, a pointer, or a native integer.
    private static bool HoldsAddress(CliTypeIdentity type)
    {
        type = type.Unmodified();
        return type is { Shape: CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer } &&
            FlowReferents.ReferenceElement(type) is null ||
            type is { StackKind: CliValueKind.NativeInt, IsValueType: true, Shape: CliTypeShape.Primitive };
    }

    // Where an address of the type points, as a signature declares it: memory of a by-reference type's element type,
    // which only Unsafe's methods (followed by origin) reinterpret. A pointer of one type converts to any other without
    // an instruction, so what a pointer, a native integer or an address of a generic parameter's type points into is
    // memory the body does not name.
    private static ImmutableArray<AddressOrigin> Declared(CliTypeIdentity? type)
    {
        type = type?.Unmodified();
        if (type is not { Shape: CliTypeShape.ManagedByReference, ElementType: { } element })
            return [];
        element = element.Unmodified();
        return element.ContainsGenericParameters
            ? []
            : [new AddressOrigin.Memory(new AddressMemory(element))];
    }

    // The element a by-reference place of the type reads and writes: none for a pointer, a number, or an element of a
    // generic parameter's type.
    private static CliTypeIdentity? AddressElement(CliTypeIdentity? type) =>
        type?.Unmodified() is { Shape: CliTypeShape.ManagedByReference, ElementType: { } element } &&
        element.Unmodified() is { ContainsGenericParameters: false } unmodified
            ? unmodified
            : null;

    private static bool IsReference(CliTypeIdentity type) => type.StackKind == CliValueKind.ManagedReference;

    // A struct, whose fields are nodes of their own: not a primitive, enum's underlying number or pointer.
    private static bool IsStruct(CliTypeIdentity? type) =>
        type is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation, ContainsGenericParameters: false };
}
