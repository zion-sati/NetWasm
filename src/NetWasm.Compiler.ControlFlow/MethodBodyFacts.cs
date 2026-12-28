// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>What the stages after the analysis read of every method's body before they compile any.</summary>
/// <param name="Instructions">
/// The instructions such a stage may ask about: all of a body this compile read, and of one the last compile kept only
/// those that mean something to the whole program.
/// </param>
/// <param name="LocalTypes">The types of the locals.</param>
/// <param name="ExceptionRegions">The protected blocks and their handlers.</param>
public sealed record MethodBodyFacts(
    ImmutableArray<CilInstruction> Instructions,
    ImmutableArray<CliTypeIdentity> LocalTypes,
    ImmutableArray<CilExceptionRegion> ExceptionRegions)
{
    /// <summary>The instructions that name a type whose Type object is static data, as typeof does.</summary>
    public ImmutableArray<CilInstruction> StaticTypeObjects { get; } = [.. Instructions.Where(CilTypeMaterialization.UsesStaticTypeObject)];

    /// <summary>The instructions that read a field's constant data in place.</summary>
    public ImmutableArray<CilInstruction> ConstantData { get; } =
        [.. Instructions.Where(static instruction => instruction.Operation is CilOperation.CreateReadOnlySpanFromRva or CilOperation.LoadStaticDataElement)];

    /// <summary>Whether it calls GetType on an object whose type is unknown.</summary>
    public bool ReadsObjectType { get; } = Instructions.Any(static instruction =>
        instruction.Operation == CilOperation.GetObjectType && !CilTypeMaterialization.UsesStaticTypeObject(instruction));

    /// <summary>Whether it creates an array with lower bounds by its constructor.</summary>
    public bool CreatesBoundedArray { get; } =
        Instructions.Any(static instruction => instruction.Operation == CilOperation.NewBoundedRectangularArray);

    // What the compiler warns of in the body.
    public MissingMemberReference? MissingMember { get; init; }
    public GenericRecursionCut? GenericRecursion { get; init; }
    public UndefinedUnsafeAccessor? UndefinedAccessor { get; init; }

    /// <summary>The attribute types whose queries in the body have a case for each type of the program that carries one.</summary>
    public ImmutableArray<CliTypeIdentity> AskedAttributes { get; init; } = [];

    /// <summary>The members looked up by name whose answers the body has.</summary>
    public ImmutableArray<AskedMember> AskedMembers { get; init; } = [];

    public bool HasFilter => ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Filter);

    internal static MethodBodyFacts Of(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new(body.Instructions, body.LocalSignatureTypes, body.ExceptionRegions)
        {
            MissingMember = body.MissingMember,
            GenericRecursion = body.GenericRecursion,
            UndefinedAccessor = body.UndefinedAccessor,
            AskedAttributes = body.AskedAttributes,
            AskedMembers = body.AskedMembers,
        };
    }
}
