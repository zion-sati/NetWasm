// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO.Hashing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A 128-bit content fingerprint (XXH3-128): fast, and wide enough that two
/// different answers do not collide in practice; it is not a security boundary.</summary>
internal readonly record struct UnitFingerprint(ulong First, ulong Second);

/// <summary>
/// Accumulates a value's content, field by field and length-prefixed, and fingerprints it.
/// Each Add writes a tag-free, fixed layout, so two different values of one shape cannot
/// collide by concatenation.
/// </summary>
/// <remarks>
/// The content is staged in the builder and hashed block by block once it outgrows the stage: XXH3 appended in blocks
/// is XXH3 of the blocks' concatenation, so the fingerprint is the content's, while a short value allocates nothing and
/// a long one only the hash state. Buffering the whole content allocated a growing array for every fingerprint, about
/// 60 GB of the issue-253 three-app's O0 emission (type test sites name every type they match).
/// </remarks>
internal ref struct UnitFingerprintBuilder
{
    private const int StageLength = 256;

    private Stage _stage;
    private int _staged;
    private XxHash128? _hash;
    private ImmutableArray<ProgramNumber>.Builder? _numbers;

    // A type test site's matching types and a dispatch site's targets, fingerprinted once for each array: every site
    // testing one target, or dispatching through one slot use, shares its array, and adding the members again for each
    // site took 13 s of the issue-253 SampleApp's emission CPU on four cores. A site adds its list's fingerprint; keeping
    // the members' bytes for each array instead allocated about 10 GB over that compile.
    private static readonly ConditionalWeakTable<CliTypeIdentity[], StrongBox<UnitFingerprint>> s_matchingTypes = new();
    private static readonly ConditionalWeakTable<DispatchTargetModel[], StrongBox<UnitFingerprint>> s_targets = new();

    public void Add(bool value) => Add(value ? 1 : 0);

    public void Add(int value)
    {
        if (_staged > StageLength - sizeof(int)) Flush();
        BinaryPrimitives.WriteInt32LittleEndian(((Span<byte>)_stage)[_staged..], value);
        _staged += sizeof(int);
    }

    public void Add(long value)
    {
        if (_staged > StageLength - sizeof(long)) Flush();
        BinaryPrimitives.WriteInt64LittleEndian(((Span<byte>)_stage)[_staged..], value);
        _staged += sizeof(long);
    }

    // A number the program may move: what it is of and whether there is one are content, which one it is is kept apart.
    public void Add(ProgramNumber number)
    {
        Add((int)number.Kind);
        Add(number.IsNone);
        Add(number.Offset);
        (_numbers ??= ImmutableArray.CreateBuilder<ProgramNumber>(1)).Add(new(number.Kind, number.Value));
    }

    public void Add(string? value)
    {
        if (value is null)
        {
            Add(-1);
            return;
        }
        var length = System.Text.Encoding.UTF8.GetByteCount(value);
        Add(length);
        if (length > StageLength)
        {
            var rented = ArrayPool<byte>.Shared.Rent(length);
            System.Text.Encoding.UTF8.GetBytes(value, rented);
            Write(rented.AsSpan(0, length));
            ArrayPool<byte>.Shared.Return(rented);
            return;
        }
        if (_staged > StageLength - length) Flush();
        System.Text.Encoding.UTF8.GetBytes(value, ((Span<byte>)_stage)[_staged..]);
        _staged += length;
    }

    public void Add(ReadOnlySpan<byte> value)
    {
        Add(value.Length);
        Write(value);
    }

    public void Add(ImmutableArray<int> values)
    {
        Add(values.IsDefault ? -1 : values.Length);
        if (values.IsDefault) return;
        foreach (var value in values) Add(value);
    }

    public void Add(IEnumerable<int> values)
    {
        var list = values as IReadOnlyCollection<int> ?? [.. values];
        Add(list.Count);
        foreach (var value in list) Add(value);
    }

    public void Add(CliTypeIdentity? type) => Add(type?.CanonicalName);

    // A member a fact may lack fingerprints as none, as a missing type does.
    public void Add(MethodInstanceModel? method) => Add(method?.CanonicalName);

    public void Add(FieldInstanceModel? field) => Add(field?.CanonicalName);

    public void Add(WasmFunctionImport import)
    {
        Add(import.Module);
        Add(import.Name);
        Add(import.Type.Parameters.Length);
        foreach (var parameter in import.Type.Parameters) Add((int)parameter);
        Add((int)import.Type.Result);
    }

    public void Add(EntityKey key)
    {
        Add(key.Assembly.Name);
        Add(key.MetadataToken);
    }

    public void Add(ObjectLayout layout)
    {
        Add(layout.TypeId);
        Add(layout.LastSubtypeId);
        Add(layout.Size);
        Add(layout.ReferenceOffsets);
    }

    public void Add(ValueLayout layout)
    {
        Add(layout.Type);
        Add(layout.Size);
        Add(layout.Alignment);
        Add(layout.ReferenceOffsets);
        Add(layout.ByReferenceOffsets);
    }

    public void Add(FieldLayout layout)
    {
        Add(layout.Offset);
        Add(layout.Size);
        Add(layout.Type);
    }

    public void Add(StaticFieldLayout layout) => Add(layout.Address);

    public void Add(StringLayout layout)
    {
        Add(layout.Address);
        Add(layout.Length);
        Add(layout.DataOffset);
    }

    // A method's analyzed body: its CIL by resolved identity (never by metadata token, which
    // shifts when the assembly gains a member), its locals, its exception regions and the
    // proofs analysis attached. Structuring is a function of these and the compile's
    // structuring policy, so a method whose body fingerprints the same structures the same.
    public void Add(NetWasm.Compiler.ControlFlow.ManagedMethodBody method)
    {
        var body = method.Body;
        Add(method.Method.CanonicalName);
        Add(body.MaxStack);
        Add(body.Locals.Select(local => (int)local));
        Add(body.LocalSignatureTypes.Length);
        foreach (var type in body.LocalSignatureTypes) Add(type);
        Add(body.Instructions.Length);
        foreach (var instruction in body.Instructions) Add(instruction);
        // As the structured header carries them. Which references are proven non-null
        // can depend on the rest of the program, as a constructor's this does on its
        // callers, so those offsets count too.
        Add(body.ArrayBoundsProof is not null);
        if (body.ArrayBoundsProof is { } proof) Add(proof.NonNullOffsets.Order());
        Add(body.IntegerCheckProof is not null);
        // Whether this is young at entry depends on every caller, and decides which stores are recorded.
        Add(body.YoungThisAtEntry);
        Add(body.NonNullArguments.Order());
        Add(body.NonNullFields.Count);
        foreach (var field in body.NonNullFields.OrderBy(static key => key.ToString(), StringComparer.Ordinal)) Add(field);
        Add(body.PinnedLocals.Order());
        // localsinit decides what localloc and the value frame's entry zero.
        Add(body.InitializesLocals);
        Add(body.ExceptionRegions.Length);
        foreach (var region in body.ExceptionRegions)
        {
            Add((int)region.Kind);
            Add(region.TryOffset);
            Add(region.TryLength);
            Add(region.HandlerOffset);
            Add(region.HandlerLength);
            Add(region.FilterOffset ?? -1);
            Add(region.CatchType is { } catchType ? UnitQueryKeys.Of(catchType) : null);
            Add(region.CatchTypeIdentity);
        }
    }

    public void Add(CilInstruction instruction)
    {
        Add(instruction.Offset);
        Add(instruction.NextOffset);
        Add(instruction.OriginalOffset ?? -1);
        Add(instruction.SequencePointOffset ?? -1);
        Add(instruction.CallSite);
        for (var link = instruction.InlinedFrom; link is not null; link = link.Outer) Add(link.Method);
        Add((string?)null);
        Add(instruction.Suspends ? 1 : 0);
        Add((int)instruction.Operation);
        switch (instruction.Operand)
        {
            case CilOperand.None:
                Add(0);
                break;
            case CilOperand.ConstantI4 constant:
                Add(1); Add(constant.Value);
                break;
            case CilOperand.ConstantI8 constant:
                Add(2); Add(constant.Value);
                break;
            case CilOperand.ConstantF4 constant:
                Add(3); Add(BitConverter.SingleToInt32Bits(constant.Value));
                break;
            case CilOperand.ConstantF8 constant:
                Add(4); Add(BitConverter.DoubleToInt64Bits(constant.Value));
                break;
            case CilOperand.Index index:
                Add(5); Add(index.Value);
                break;
            case CilOperand.BranchTarget target:
                Add(6); Add(target.Offset);
                break;
            case CilOperand.Entity entity:
                Add(8); Add(entity.Key);
                break;
            case CilOperand.MethodInstance method:
                Add(9); Add(method.Value.CanonicalName);
                break;
            case CilOperand.FieldInstance field:
                Add(10); Add(field.Value.CanonicalName);
                break;
            case CilOperand.TypeIdentity type:
                Add(11); Add(type.Value);
                break;
            case CilOperand.ExactType type:
                Add(12); Add(type.Value);
                break;
            case CilOperand.CallSite site:
                Add(13);
                Add(site.Unmanaged);
                Add(site.Signature.ReturnSignatureType);
                Add(site.Signature.ParameterSignatureTypes.Length);
                foreach (var parameter in site.Signature.ParameterSignatureTypes) Add(parameter);
                break;
            case CilOperand.NumericConversion conversion:
                Add(14);
                Add(conversion.BitWidth);
                Add(conversion.DestinationUnsigned);
                Add(conversion.Checked);
                Add(conversion.SourceUnsigned);
                Add(conversion.Native);
                break;
            case CilOperand.UserString text:
                Add(15); Add(text.Value);
                break;
            case CilOperand.ArrayInitializerData data:
                Add(16); Add(data.Field.CanonicalName); Add(data.Value.AsSpan());
                break;
            case CilOperand.NeverRuns:
                Add(18);
                break;
            case CilOperand.VectorBytes lanes:
                Add(19); Add(lanes.Low); Add(lanes.High);
                break;
            // The last of the closed set of operands (UnitFingerprintOperandTests counts them).
            default:
                var span = (CilOperand.ReadOnlySpanData)instruction.Operand;
                Add(17);
                Add(span.Field.CanonicalName);
                Add(span.SpanType);
                Add(span.ElementType);
                Add(span.ElementCount);
                Add(span.Field.Definition.InitialData.AsSpan());
                break;
        }
    }

    public void Add(MethodRootMap map)
    {
        Add(map.Method);
        Add(map.Slots.Count);
        foreach (var (source, slot) in map.Slots.OrderBy(pair => pair.Value))
        {
            Add(source);
            Add(slot);
        }
        Add(map.Safepoints.Count);
        foreach (var (offset, safepoint) in map.Safepoints.OrderBy(pair => pair.Key))
        {
            Add(offset);
            Add(safepoint.IlOffset);
            Add(safepoint.Roots.Length);
            foreach (var root in safepoint.Roots) Add(root);
            Add(safepoint.ConstructorCallRoots.Length);
            foreach (var root in safepoint.ConstructorCallRoots) Add(root);
            Add(safepoint.Deferrable.Length);
            foreach (var root in safepoint.Deferrable) Add(root);
            Add(safepoint.IdleTargets.Count);
            foreach (var target in safepoint.IdleTargets.Order(StringComparer.Ordinal)) Add(target);
        }
        Add(map.AnchorPlan.Anchors.Length);
        foreach (var anchor in map.AnchorPlan.Anchors)
        {
            Add((int)anchor.Location.Kind);
            Add(anchor.Location.Index);
            Add(anchor.BackingType);
        }
        Add(map.AnchorPlan.Assignments.Count);
        foreach (var (offset, assignments) in map.AnchorPlan.Assignments.OrderBy(pair => pair.Key))
        {
            Add(offset);
            Add(assignments.Length);
            // Assignments are small value records whose generated text lists every field.
            foreach (var assignment in assignments) Add(assignment.ToString());
        }
        Add(map.UnrecordedStores.Count);
        foreach (var offset in map.UnrecordedStores.Order()) Add(offset);
    }

    public void Add(RootSource source)
    {
        Add((int)source.Kind);
        Add(source.Index);
        Add(source.ByteOffset);
    }

    public void Add(ManagedCallSite site)
    {
        Add(site.Key.Caller.CanonicalName);
        Add(site.Key.InstructionOffset);
        Add((int)site.Operation);
        Add(site.TargetIdentity.CanonicalName);
        Add(site.Target.CanonicalName);
        Add(site.ConstrainedType);
    }

    public void Add(ManagedByRefMethodEffects effects)
    {
        Add(effects.WrittenArguments.Order());
        Add(effects.EscapedArguments.Order());
        Add(effects.ReturnedArgumentAliases.Order());
    }

    public void Add(DispatchCallSiteModel site)
    {
        Add(site.Caller);
        Add(site.IlOffset);
        Add(site.Declaration.CanonicalName);
        Add(site.SharesObjectDispatch);
        Add(site.PreciseTargets);
        Add(site.OpenReceivers);
        Add(s_targets.GetValue(
            ImmutableCollectionsMarshal.AsArray(site.Targets) ??
                throw new ArgumentException("A dispatch site names no targets.", nameof(site)),
            static targets =>
            {
                var list = new UnitFingerprintBuilder();
                list.Add(targets.Length);
                foreach (var target in targets)
                {
                    list.Add(target.ReceiverType);
                    list.Add(target.Method.CanonicalName);
                }
                return new(list.Finish());
            }).Value);
        // An audit build checks the receiver against the analysis's set, which other methods' code can change.
        Add(site.AuditedReceivers.IsDefault ? -1 : site.AuditedReceivers.Length);
        if (!site.AuditedReceivers.IsDefault)
        {
            foreach (var receiver in site.AuditedReceivers) Add(receiver);
            // An audited site carries its message (ReceiverFlowReportingClosureBuilder sets both together).
            Add(site.AuditMessage!);
        }
    }

    public void Add(TypeTestSiteModel site)
    {
        Add(site.Caller);
        Add(site.IlOffset);
        Add(site.TargetType);
        Add(s_matchingTypes.GetValue(
            ImmutableCollectionsMarshal.AsArray(site.MatchingTypes) ??
                throw new ArgumentException("A type test site names no matching types.", nameof(site)),
            static types =>
            {
                var list = new UnitFingerprintBuilder();
                list.Add(types.Length);
                foreach (var type in types) list.Add(type);
                return new(list.Finish());
            }).Value);
    }

    private void Add(UnitFingerprint value)
    {
        Add((long)value.First);
        Add((long)value.Second);
    }

    // Everything added so far, as an answer: its fingerprint and the numbers it holds.
    public UnitAnswer Answer() => new(Digest(), _numbers?.ToImmutable() ?? []);

    // The fingerprint of everything added so far; adding more and finishing again fingerprints all of it. It would not tell
    // two numbers apart, so content that holds some is an answer.
    public UnitFingerprint Finish() => _numbers is null
        ? Digest()
        : throw new InvalidOperationException("A fingerprint alone does not hold the program's numbers; finish an answer.");

    private UnitFingerprint Digest()
    {
        UInt128 digest;
        if (_hash is null)
        {
            digest = XxHash128.HashToUInt128(((ReadOnlySpan<byte>)_stage)[.._staged]);
        }
        else
        {
            Flush();
            digest = _hash.GetCurrentHashAsUInt128();
        }
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    private void Write(ReadOnlySpan<byte> value)
    {
        if (value.Length >= StageLength)
        {
            Flush();
            _hash!.Append(value);
            return;
        }
        if (_staged > StageLength - value.Length) Flush();
        value.CopyTo(((Span<byte>)_stage)[_staged..]);
        _staged += value.Length;
    }

    private void Flush()
    {
        (_hash ??= new()).Append(((ReadOnlySpan<byte>)_stage)[.._staged]);
        _staged = 0;
    }

    [InlineArray(StageLength)]
    private struct Stage
    {
        private byte _first;
    }
}
