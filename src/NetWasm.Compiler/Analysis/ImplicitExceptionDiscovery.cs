// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class ImplicitExceptionDiscovery(
    IMethodRepository methods,
    ISymbolFormatter symbols,
    IRuntimeIntrinsicExceptionRequirementProvider runtimeIntrinsics,
    IVectorCallClassifier vectorCalls) :
    IImplicitExceptionDiscovery
{
    public ImmutableArray<ReachabilityExceptionRequirement> Discover(
        CilMethodBody body,
        CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        var requirements = ImmutableArray.CreateBuilder<ReachabilityExceptionRequirement>();
        switch (instruction.Operation)
        {
            case CilOperation.NewObject:
            case CilOperation.Box:
                requirements.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
                break;
            case CilOperation.Unbox:
            case CilOperation.UnboxAny:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                requirements.Add(new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException"));
                break;
            case CilOperation.NewArray:
            case CilOperation.NewRectangularArray:
            case CilOperation.NewBoundedRectangularArray:
                requirements.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
                requirements.Add(new(ManagedExceptionKind.Overflow, "System.OverflowException"));
                if (instruction.Operation == CilOperation.NewBoundedRectangularArray)
                {
                    requirements.Add(new(
                        ManagedExceptionKind.ArgumentOutOfRange, "System.ArgumentOutOfRangeException"));
                }
                break;
            // Each dereferences an object reference or a managed address the emitters check for null, as desktop
            // .NET throws NullReferenceException through either (ldind decodes as ldobj, stind as stobj).
            case CilOperation.LoadField:
            case CilOperation.LoadFieldAddress:
            case CilOperation.StoreField:
            case CilOperation.LoadArrayLength:
            case CilOperation.LoadObject:
            case CilOperation.StoreObject:
            case CilOperation.CopyObject:
            case CilOperation.InitializeObject:
            case CilOperation.CompareExchange:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                break;
            // A virtual call or a virtual function's address searches the receiver's type among those the analysis
            // allows; a receiver outside them (a reference re-typed outside its contract) stops the program.
            case CilOperation.CallVirtual:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                requirements.Add(new(ManagedExceptionKind.DispatchMiss, null));
                var virtualMethod = ResolveCalledMethod(instruction.Operand);
                if (virtualMethod is not null)
                {
                    requirements.AddRange(runtimeIntrinsics.Discover(virtualMethod));
                }
                if (virtualMethod is not null &&
                    symbols.Format(virtualMethod.DeclaringType) == "System.String" &&
                    virtualMethod.Name == "get_Chars")
                {
                    requirements.Add(new(
                        ManagedExceptionKind.IndexOutOfRange,
                        "System.IndexOutOfRangeException"));
                }
                if (virtualMethod is not null &&
                    symbols.Format(virtualMethod.DeclaringType) == "System.Array" &&
                    virtualMethod.Name == "GetLength")
                {
                    requirements.Add(new(
                        ManagedExceptionKind.IndexOutOfRange,
                        "System.IndexOutOfRangeException"));
                }
                break;
            case CilOperation.LoadArrayElementReference:
            case CilOperation.LoadArrayElement:
            case CilOperation.LoadArrayElementAddress:
            case CilOperation.LoadRectangularArrayElement:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                requirements.Add(new(
                    ManagedExceptionKind.IndexOutOfRange,
                    "System.IndexOutOfRangeException"));
                // A writable address of a reference-type element checks the array's exact element
                // type, which throws on a covariant array. Without the readonly. prefix in view, any
                // element type not known to be a value type needs the exception.
                if (instruction.Operation == CilOperation.LoadArrayElementAddress &&
                    instruction.Operand is not CilOperand.TypeIdentity { Value.IsValueType: true })
                {
                    requirements.Add(new(
                        ManagedExceptionKind.ArrayTypeMismatch,
                        "System.ArrayTypeMismatchException"));
                }
                break;
            case CilOperation.LoadStaticDataElement:
                requirements.Add(new(
                    ManagedExceptionKind.IndexOutOfRange,
                    "System.IndexOutOfRangeException"));
                break;
            case CilOperation.StoreArrayElementReference:
            case CilOperation.StoreArrayElement:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                requirements.Add(new(
                    ManagedExceptionKind.IndexOutOfRange,
                    "System.IndexOutOfRangeException"));
                // Only a reference store is checked against the array's element type, and not one the array store
                // proof finds exact. A stelem of a type not known to be a value type may store references.
                if (instruction.Operand is not CilOperand.TypeIdentity { Value.IsValueType: true } &&
                    body.ArrayStoreProof?.ProvesExact(body.Instructions, instruction) != true)
                {
                    requirements.Add(new(
                        ManagedExceptionKind.ArrayTypeMismatch,
                        "System.ArrayTypeMismatchException"));
                }
                break;
            case CilOperation.StoreRectangularArrayElement:
            case CilOperation.LoadRectangularArrayElementAddress:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                requirements.Add(new(
                    ManagedExceptionKind.IndexOutOfRange,
                    "System.IndexOutOfRangeException"));
                requirements.Add(new(
                    ManagedExceptionKind.ArrayTypeMismatch,
                    "System.ArrayTypeMismatchException"));
                break;
            case CilOperation.Divide:
            case CilOperation.DivideUnsigned:
            case CilOperation.Remainder:
            case CilOperation.RemainderUnsigned:
                requirements.Add(new(ManagedExceptionKind.DivideByZero, "System.DivideByZeroException"));
                // Only a signed MinValue / -1 or MinValue % -1 overflows.
                if (instruction.Operation is CilOperation.Divide or CilOperation.Remainder)
                {
                    requirements.Add(new(ManagedExceptionKind.Overflow, "System.OverflowException"));
                }
                break;
            case CilOperation.AddChecked:
            case CilOperation.AddCheckedUnsigned:
            case CilOperation.SubtractChecked:
            case CilOperation.SubtractCheckedUnsigned:
            case CilOperation.MultiplyChecked:
            case CilOperation.MultiplyCheckedUnsigned:
                requirements.Add(new(ManagedExceptionKind.Overflow, "System.OverflowException"));
                break;
            case CilOperation.ConvertNumeric when
                instruction.Operand is CilOperand.NumericConversion { Checked: true }:
                requirements.Add(new(ManagedExceptionKind.Overflow, "System.OverflowException"));
                break;
            // As desktop's JIT does, where ECMA-335 names ArithmeticException.
            case CilOperation.CheckFinite:
                requirements.Add(new(ManagedExceptionKind.Overflow, "System.OverflowException"));
                break;
            case CilOperation.LoadVirtualFunction:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                requirements.Add(new(ManagedExceptionKind.DispatchMiss, null));
                break;
            case CilOperation.CastClass:
                requirements.Add(new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException"));
                break;
            // A managed calli whose pointer holds no method its signature admits stops the program; an unmanaged one
            // calls native code.
            case CilOperation.CallIndirect when instruction.Operand is not CilOperand.CallSite { Unmanaged: true }:
                requirements.Add(new(ManagedExceptionKind.DispatchMiss, null));
                break;
            case CilOperation.MaterializeType when !CilTypeMaterialization.IsConstant(instruction):
                requirements.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
                break;
            case CilOperation.MaterializeMethod:
            case CilOperation.MaterializeField:
                requirements.Add(new(
                    ManagedExceptionKind.Argument,
                    "System.ArgumentException"));
                break;
            case CilOperation.GetObjectType:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                if (!CilTypeMaterialization.IsExactObjectType(instruction))
                {
                    requirements.Add(new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException"));
                }
                break;
            case CilOperation.Throw:
                requirements.Add(new(ManagedExceptionKind.NullReference, "System.NullReferenceException"));
                break;
            case CilOperation.Call:
                var called = ResolveCalledMethod(instruction.Operand);
                if (called is null)
                {
                    break;
                }
                requirements.AddRange(runtimeIntrinsics.Discover(called).Where(requirement =>
                    requirement.Kind != ManagedExceptionKind.NotSupported ||
                    !vectorCalls.WorksOnSupportedElements(called, (instruction.Operand as CilOperand.MethodInstance)?.Value)));
                break;
        }
        // A division, DivRem call, checked operation or checked conversion whose operands the body's integer check
        // proof keeps in range is emitted without that check (IntegerCheckEliminator), so it throws nothing.
        var proof = body.IntegerCheckProof;
        return requirements.Where(requirement => requirement.Kind switch
            {
                ManagedExceptionKind.DivideByZero => proof?.ProvesNonZeroDivisor(body.Instructions, instruction) != true,
                ManagedExceptionKind.Overflow => proof?.ProvesNoOverflow(body.Instructions, instruction) != true,
                _ => true,
            }).Distinct().ToImmutableArray();

        MethodDefinitionModel? ResolveCalledMethod(CilOperand operand) => operand switch
        {
            CilOperand.Entity target => methods.GetMethod(target.Key),
            CilOperand.MethodInstance target => target.Value.Definition,
            _ => null,
        };
    }
}
