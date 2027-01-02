// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The intrinsics that expand to a list of types an edit can add to. Those that list members are not among them, since code asks for
// members by name (AskedMember), and what they are given is already of the member's type. Delegate.DynamicInvoke unboxes any object, and a
// number from any enum of it or of a narrower number. A call on a value whose type the code names answers for that type, whatever types
// there are, and holds the table of an enum that it puts into text. A call that only compares or converts reads no table, which
// EnumMetadataRequirementClassifier says of each.
internal sealed class TypeListCaseFinder(IKnownReceiverReader receivers) : ITypeCaseFinder
{
    private readonly IKnownReceiverReader _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));

    public static FrozenDictionary<RuntimeIntrinsic, ImmutableArray<UnitTypeCaseReason>> Reasons { get; } = new Dictionary<RuntimeIntrinsic, ImmutableArray<UnitTypeCaseReason>>
    {
        [RuntimeIntrinsic.AllocateUninitializedObject] = [UnitTypeCaseReason.UninitializedObjects],
        [RuntimeIntrinsic.RunClassConstructor] = [UnitTypeCaseReason.StaticConstructors],
        [RuntimeIntrinsic.StructMarshallingData] = [UnitTypeCaseReason.StructMarshalling],
        [RuntimeIntrinsic.StructMarshallingFieldNames] = [UnitTypeCaseReason.StructMarshalling],
        [RuntimeIntrinsic.StructMarshallingConstruct] = [UnitTypeCaseReason.StructMarshalling],
        [RuntimeIntrinsic.ArrayCreateInstance] = [UnitTypeCaseReason.ValueArrays],
        [RuntimeIntrinsic.ArrayCreateRectangularInstance] = [UnitTypeCaseReason.ValueArrays],
        [RuntimeIntrinsic.ArrayCreateBoundedInstance] = [UnitTypeCaseReason.ValueArrays],
        [RuntimeIntrinsic.ArrayPrimitiveElementType] = [UnitTypeCaseReason.ValueArrays],
        [RuntimeIntrinsic.ArrayCreateSharedInstance] = [UnitTypeCaseReason.SharedArrays],
        [RuntimeIntrinsic.NullableGetUnderlyingType] = [UnitTypeCaseReason.NullableTypes],
        [RuntimeIntrinsic.ArraySetValue] = [UnitTypeCaseReason.NullableTypes],
        [RuntimeIntrinsic.ArrayGetValue] = [UnitTypeCaseReason.ArrayElements],
        [RuntimeIntrinsic.DelegateClone] = [UnitTypeCaseReason.DelegateTypes],
        [RuntimeIntrinsic.DelegateDynamicInvoke] = [UnitTypeCaseReason.DelegateTypes, UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate] = [UnitTypeCaseReason.DelegateTypes],
        [RuntimeIntrinsic.EnumEquals] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumGetHashCode] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumCompareTo] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumGetTypeCode] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumHasFlag] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumGetNames] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumGetName] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumGetValues] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumIsDefined] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumGetMetadata] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumGetUnderlyingType] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumToString] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumFormat] = [UnitTypeCaseReason.EnumTypes, UnitTypeCaseReason.EnumTables],
        [RuntimeIntrinsic.EnumToObject] = [UnitTypeCaseReason.EnumTypes],
        [RuntimeIntrinsic.EnumConvert] = [UnitTypeCaseReason.EnumTypes],
    }.ToFrozenDictionary();

    // Those of a call on a value whose type the code names.
    public static FrozenDictionary<RuntimeIntrinsic, ImmutableArray<UnitTypeCaseReason>> NamedReasons { get; } = new Dictionary<RuntimeIntrinsic, ImmutableArray<UnitTypeCaseReason>>
    {
        [RuntimeIntrinsic.EnumToString] = [UnitTypeCaseReason.NamedEnumText],
        [RuntimeIntrinsic.EnumFormat] = [UnitTypeCaseReason.NamedEnumText],
    }.ToFrozenDictionary();

    public IEnumerable<TypeCase> Find(IReadOnlyList<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(metadata);
        var cases = new List<TypeCase>();
        // Only CoreLib's own methods are intrinsics, so a token tells one, and each is asked for once.
        var reasons = new Dictionary<int, (ImmutableArray<UnitTypeCaseReason> Listed, ImmutableArray<UnitTypeCaseReason> Named)>();
        foreach (var method in methods)
        {
            var instructions = method.Body.Instructions;
            for (var at = 0; at < instructions.Length; at++)
            {
                var instruction = instructions[at];
                if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual)) continue;
                var called = CilOperands.MethodKey(instruction.Operand);
                if (!CoreLibrary.Declares(called)) continue;
                if (!reasons.TryGetValue(called.MetadataToken, out var found)) reasons.Add(called.MetadataToken, found = ReasonsOf(called, metadata.Intrinsics));
                if (found.Listed.IsEmpty) continue;
                if (_receivers.Read(instructions, at) is not { } receiver)
                {
                    foreach (var reason in found.Listed) cases.Add(new(reason, null, method.Method));
                }
                else if (!found.Named.IsEmpty)
                {
                    var named = metadata.TypeDefinitions.ResolveTypeIdentity(receiver).Key;
                    foreach (var reason in found.Named) cases.Add(new(reason, null, method.Method) { Enum = named });
                }
            }
        }

        return cases;
    }

    private static (ImmutableArray<UnitTypeCaseReason> Listed, ImmutableArray<UnitTypeCaseReason> Named) ReasonsOf(EntityKey called, IRuntimeIntrinsicRegistry intrinsics) =>
        intrinsics.TryGetIntrinsic(called, out var intrinsic) ? (Reasons.GetValueOrDefault(intrinsic, []), NamedReasons.GetValueOrDefault(intrinsic, [])) : ([], []);
}
