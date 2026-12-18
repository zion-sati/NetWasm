// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// What one method adds to the whole program, and the definition it comes from; with its dispatched calls in offset order
/// where the contribution covers what it gives the receiver flow (MethodFlowContributionRecorder).
/// </summary>
internal readonly record struct MethodContribution(EntityKey Definition, InputFingerprint Fingerprint)
{
    public System.Collections.Immutable.ImmutableArray<FlowSiteRecord> FlowSites { get; init; } = [];
}

/// <summary>
/// Fingerprints what a method's analysis adds to the whole program: the types, strings,
/// methods, fields and entities it names and how, its dispatches by declaration, its
/// callable methods and descriptors, its exception needs and catch types, the constructors
/// it chains to before it can collect, whether it allocates by itself, the shape of its
/// exception regions and its requirement flags. Each list is taken as a sorted set, and
/// nothing keyed by the method's own IL offsets is included, since those reach no other
/// method: an edit that only moves code keeps its contribution.
/// </summary>
internal static class MethodContributionFingerprint
{
    private static readonly GarbageCollection.CollectionReturnPathAnalyzer ReturnPaths = new();

    public static InputFingerprint Of(ReachableMethodAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var hash = new XxHash128();
        var facts = analysis.Instructions;
        var names = new List<string>();
        void Set(int tag)
        {
            names.Sort(StringComparer.Ordinal);
            Int(hash, tag);
            string? last = null;
            foreach (var name in names)
            {
                if (string.Equals(name, last, StringComparison.Ordinal)) continue;
                Text(hash, name);
                last = name;
            }
            Int(hash, -1);
            names.Clear();
        }
        foreach (var type in facts.RuntimeTypes) names.Add(type.CanonicalName);
        Set(1);
        foreach (var type in facts.ConstructedTypes) names.Add(type.CanonicalName);
        Set(2);
        foreach (var type in facts.AllocatedTypes) names.Add(type.CanonicalName);
        Set(3);
        foreach (var type in facts.Types) names.Add(type.ToString());
        Set(4);
        names.AddRange(facts.Strings);
        Set(5);
        foreach (var method in facts.Methods) names.Add($"{(int)method.Operation}:{method.Method.CanonicalName}");
        Set(6);
        foreach (var entity in facts.Entities) names.Add($"{(int)entity.Operation}:{entity.Entity}");
        Set(7);
        foreach (var field in facts.Fields) names.Add(field.CanonicalName);
        Set(8);
        foreach (var dispatch in facts.Dispatches)
        {
            var declaration = dispatch.Declaration;
            names.Add($"{(int)declaration.Operation}:{declaration.Declaration.CanonicalName}:{declaration.ReceiverBound?.CanonicalName}");
        }
        Set(9);
        foreach (var method in facts.CallableMethods) names.Add(method.CanonicalName);
        Set(10);
        foreach (var method in facts.MethodDescriptors) names.Add(method.CanonicalName);
        Set(11);
        foreach (var field in facts.FieldDescriptors) names.Add(field.CanonicalName);
        Set(12);
        foreach (var method in facts.NativeCallbacks) names.Add(method.CanonicalName);
        Set(13);
        foreach (var site in facts.CallSites)
            names.Add($"{(int)site.Operation}:{site.TargetIdentity.CanonicalName}:{site.Target.CanonicalName}:{site.ConstrainedType?.CanonicalName}");
        Set(14);
        foreach (var requirement in analysis.Exceptions) names.Add($"{(int)requirement.Kind}:{requirement.TypeName}");
        Set(15);
        foreach (var type in analysis.CatchTypes) names.Add(type.ToString());
        Set(16);
        foreach (var type in analysis.RequiredTypes) names.Add(type.CanonicalName);
        Set(17);
        // The constructors it chains to with its own this before anything in it can collect: whether their this is
        // young when they start, and so which of their stores a collector with generations is told of, depends on it.
        foreach (var (_, target) in Generations.YoungConstructorChains.Of(analysis.Body.Method, analysis.Body.Body))
            names.Add(target.CanonicalName);
        Set(18);
        Int(hash, (facts.RequiresTypeFacts ? 1 : 0) |
            (facts.RequiresGenericArguments ? 4 : 0) | (facts.RequiresMemberNames ? 8 : 0) |
            (facts.RequiresDeclaringTypes ? 16 : 0) | (facts.RequiresGenericDefinitions ? 32 : 0) |
            (facts.RequiresAssemblies ? 64 : 0) | (facts.RequiresElementTypes ? 128 : 0) |
            (facts.RequiresTypeAttributes ? 256 : 0) | (facts.RequiresInterfaces ? 512 : 0) |
            (facts.RequiresManifestResources ? 1024 : 0) | (facts.RequiresAssemblyNames ? 2048 : 0) |
            (facts.RequiresAssemblyEnumeration ? 4096 : 0) | (facts.RequiresNullableUnderlyingTypes ? 8192 : 0));
        // The fields it writes, static and instance: whether any reachable code writes a field decides whether the
        // unwritten-field folds fold every load of it, in any method.
        var instructions = analysis.Body.Body.Instructions;
        HashSet<int>? entered = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Constants.FieldWrites.Writes(analysis.Body.Body, index, ref entered))
                names.Add(CilOperands.FieldKey(instructions[index].Operand).ToString());
        }
        Set(19);
        // Whether the body allocates by itself: with the methods it calls, that decides which
        // methods allocate, and so every caller's safepoints.
        var allocates = false;
        foreach (var instruction in analysis.Body.Body.Instructions)
        {
            if (!CilSafepointClassifier.RequiresUnconditionalRootDecision(instruction)) continue;
            allocates = true;
            break;
        }
        Int(hash, allocates ? 1 : 0);
        // Whether it can return after collecting by itself (an allocation it can return after, a raise a handler that
        // returns takes), and what it calls or initializes at points it can return after: with the methods it calls, that
        // decides which methods return after collecting, and so whether a caller publishes its normal path's roots
        // around a call to it. Turning a throw after an allocation into a return changes nothing else here.
        var paths = ReturnPaths.Analyze(analysis.Body);
        var returnsAfterAllocating = false;
        foreach (var instruction in instructions)
        {
            if (!paths.ReturningOffsets.Contains(instruction.Offset)) continue;
            returnsAfterAllocating |= CilSafepointClassifier.RequiresUnconditionalRootDecision(instruction);
            switch (instruction.Operand)
            {
                case CilOperand.MethodInstance method when instruction.Operation is CilOperation.Call or
                    CilOperation.CallVirtual or CilOperation.NewObject:
                    names.Add(method.Value.CanonicalName);
                    break;
                case CilOperand.Entity entity when instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or
                    CilOperation.NewObject or CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or
                    CilOperation.StoreStaticField:
                    names.Add(entity.Key.ToString());
                    break;
                case CilOperand.FieldInstance field when instruction.Operation is CilOperation.LoadStaticField or
                    CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField:
                    names.Add(field.Value.CanonicalName);
                    break;
            }
        }
        Set(20);
        Int(hash, (paths.ReturnsAfterRaising ? 1 : 0) | (returnsAfterAllocating ? 2 : 0));
        // Exception metadata is laid out per region, so the regions' shape is a contribution.
        var regions = analysis.Body.Body.ExceptionRegions;
        Int(hash, regions.Length);
        foreach (var region in regions)
        {
            Int(hash, (int)region.Kind);
            Text(hash, region.CatchTypeIdentity?.CanonicalName ?? "");
            Int(hash, region.FilterOffset is null ? 0 : 1);
        }
        // What each comparison with typeof holds back, which the program gains when its type's Type object can exist.
        foreach (var group in analysis.TypeSwitchGroups)
        {
            Text(hash, group.Type.CanonicalName);
            Int(hash, group.Parent);
            Guarded(group, names);
            Set(21);
        }
        var digest = hash.GetCurrentHashAsUInt128();
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    // A group's facts, each named with its kind.
    private static void Guarded(TypeSwitches.TypeSwitchGroup group, List<string> names)
    {
        var facts = group.Instructions;
        foreach (var type in facts.RuntimeTypes) names.Add("r:" + type.CanonicalName);
        foreach (var type in facts.ConstructedTypes) names.Add("c:" + type.CanonicalName);
        foreach (var type in facts.AllocatedTypes) names.Add("a:" + type.CanonicalName);
        foreach (var type in facts.Types) names.Add("t:" + type);
        foreach (var literal in facts.Strings) names.Add("s:" + literal);
        foreach (var method in facts.Methods) names.Add($"m:{(int)method.Operation}:{method.Method.CanonicalName}");
        foreach (var entity in facts.Entities) names.Add($"e:{(int)entity.Operation}:{entity.Entity}");
        foreach (var field in facts.Fields) names.Add("f:" + field.CanonicalName);
        foreach (var dispatch in facts.Dispatches)
        {
            var declaration = dispatch.Declaration;
            names.Add($"d:{(int)declaration.Operation}:{declaration.Declaration.CanonicalName}:{declaration.ReceiverBound?.CanonicalName}");
        }
        foreach (var method in facts.CallableMethods) names.Add("l:" + method.CanonicalName);
        foreach (var method in facts.MethodDescriptors) names.Add("md:" + method.CanonicalName);
        foreach (var field in facts.FieldDescriptors) names.Add("fd:" + field.CanonicalName);
        foreach (var method in facts.NativeCallbacks) names.Add("n:" + method.CanonicalName);
        foreach (var site in facts.CallSites)
            names.Add($"k:{(int)site.Operation}:{site.TargetIdentity.CanonicalName}:{site.Target.CanonicalName}:{site.ConstrainedType?.CanonicalName}");
        foreach (var requirement in group.Exceptions) names.Add($"x:{(int)requirement.Kind}:{requirement.TypeName}");
        foreach (var region in group.Regions)
        {
            if (region.CatchType is { } catchType) names.Add("h:" + catchType);
        }
        foreach (var type in group.RequiredTypes) names.Add("q:" + type.CanonicalName);
        names.Add("flags:" + ((facts.RequiresTypeFacts ? 1 : 0) |
            (facts.RequiresGenericArguments ? 4 : 0) | (facts.RequiresMemberNames ? 8 : 0) |
            (facts.RequiresDeclaringTypes ? 16 : 0) | (facts.RequiresGenericDefinitions ? 32 : 0) |
            (facts.RequiresAssemblies ? 64 : 0) | (facts.RequiresElementTypes ? 128 : 0) |
            (facts.RequiresTypeAttributes ? 256 : 0) | (facts.RequiresInterfaces ? 512 : 0) |
            (facts.RequiresManifestResources ? 1024 : 0) | (facts.RequiresAssemblyNames ? 2048 : 0) |
            (facts.RequiresAssemblyEnumeration ? 4096 : 0) | (facts.RequiresNullableUnderlyingTypes ? 8192 : 0))
            .ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static void Int(XxHash128 hash, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.Append(bytes);
    }

    private static void Text(XxHash128 hash, string value)
    {
        Int(hash, value.Length);
        hash.Append(MemoryMarshal.AsBytes(value.AsSpan()));
    }
}
