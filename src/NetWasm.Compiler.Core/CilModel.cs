// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core;

public enum CilOperation
{
    Nop,
    LoadArgument,
    LoadArgumentAddress,
    StoreArgument,
    LoadLocal,
    LoadLocalAddress,
    StoreLocal,
    LoadInt32,
    LoadInt64,
    LoadFloat32,
    LoadFloat64,
    LoadNull,
    LoadString,
    LoadTypeToken,
    LoadFieldToken,
    Duplicate,
    Pop,
    LoadField,
    LoadFieldAddress,
    StoreField,
    LoadStaticField,
    LoadStaticFieldAddress,
    StoreStaticField,
    LoadObject,
    StoreObject,
    CopyObject,
    InitializeObject,
    SizeOf,
    LocalAllocate,
    CopyBlock,
    InitializeBlock,
    InitializeArrayData,
    CreateReadOnlySpanFromRva,
    DefaultValue,
    Add,
    Subtract,
    Multiply,
    BitwiseAnd,
    BitwiseOr,
    BitwiseXor,
    ShiftLeft,
    ShiftRightSigned,
    ShiftRightUnsigned,
    Negate,
    OnesComplement,
    AddChecked,
    AddCheckedUnsigned,
    SubtractChecked,
    SubtractCheckedUnsigned,
    MultiplyChecked,
    MultiplyCheckedUnsigned,
    Divide,
    DivideUnsigned,
    Remainder,
    RemainderUnsigned,
    ConvertInt32,
    ConvertInt32Unsigned,
    ConvertInt64,
    ConvertInt64Unsigned,
    ConvertNativeInt,
    ConvertNativeUInt,
    ConvertFloat32,
    ConvertFloat64,
    ConvertFloatUnsigned,
    CheckFinite,
    ConvertNumeric,
    CompareEqual,
    CompareGreaterThanSigned,
    CompareGreaterThanUnsigned,
    CompareLessThanSigned,
    CompareLessThanUnsigned,
    Branch,
    BranchIfTrue,
    BranchIfFalse,
    BranchIfEqual,
    BranchIfNotEqual,
    BranchIfGreaterThanSigned,
    BranchIfGreaterThanUnsigned,
    BranchIfGreaterThanOrEqualSigned,
    BranchIfGreaterThanOrEqualUnsigned,
    BranchIfLessThanSigned,
    BranchIfLessThanUnsigned,
    BranchIfLessThanOrEqualSigned,
    BranchIfLessThanOrEqualUnsigned,
    Switch,
    LoadFunction,
    LoadVirtualFunction,
    CompareExchange,
    MaterializeType,
    GetObjectType,
    Call,
    CallVirtual,
    CallIndirect,
    NewObject,
    Box,
    Unbox,
    UnboxAny,
    Constrained,
    Volatile,
    Readonly,
    Unaligned,
    Break,
    NewArray,
    NewRectangularArray,
    NewBoundedRectangularArray,
    LoadArrayLength,
    LoadArrayElementReference,
    StoreArrayElementReference,
    LoadArrayElement,
    LoadArrayElementAddress,
    StoreArrayElement,
    LoadRectangularArrayElement,
    StoreRectangularArrayElement,
    LoadRectangularArrayElementAddress,
    CastClass,
    IsInstance,
    Throw,
    Rethrow,
    Leave,
    EndFinally,
    EndFilter,
    Return,
    LoadMethodToken,
    MaterializeMethod,
    MaterializeField,
    GetTypeFacts,
    LoadStaticDataElement,
    // value-if-true, value-if-false, condition (int32) -> the first when the condition is not zero, as Wasm's
    // select: the compiler's form of a branch whose arms only compute numbers, which it runs without branching.
    Select,
    // vector (v128) -> the vector's bytes picked by the operand's bytes as lane indices (VectorBytes), as Wasm's
    // i8x16.shuffle of the vector and zero: the compiler's form of a vector shuffle whose indices are constants
    // (ConstantShuffleRewriter).
    ShuffleConstant,
    // -> the operand's 16 bytes (VectorBytes) as a vector (v128), as Wasm's v128.const: the compiler's form of a
    // Vector128.Create of constants (ConstantVectorRewriter).
    LoadVector128,
    // lower (v128), upper (v128) -> the two vectors' bytes picked by the operand's bytes, each 0 to 31 (VectorBytes), as
    // Wasm's i8x16.shuffle: the compiler's form of a PackedSimd.Shuffle whose indices are constants (ConstantShuffleRewriter).
    ShufflePairConstant,
}

public abstract record CilOperand
{
    private CilOperand()
    {
    }

    public sealed record None : CilOperand;
    public sealed record ConstantI4(int Value) : CilOperand;
    public sealed record ConstantI8(long Value) : CilOperand;
    public sealed record ConstantF4(float Value) : CilOperand;
    public sealed record ConstantF8(double Value) : CilOperand;
    public sealed record Index(int Value) : CilOperand;
    public sealed record BranchTarget(int Offset) : CilOperand;
    public sealed record SwitchTargets(ImmutableArray<int> Offsets) : CilOperand;
    public sealed record Entity(EntityKey Key) : CilOperand;
    public sealed record MethodInstance(MethodInstanceModel Value) : CilOperand;
    public sealed record FieldInstance(FieldInstanceModel Value) : CilOperand;
    public sealed record TypeIdentity(CliTypeIdentity Value) : CilOperand;
    // The one type a GetObjectType's receiver can have, when it is not null.
    public sealed record ExactType(CliTypeIdentity Value) : CilOperand;
    // A throw that never runs: the one after a call to a method that never returns, which ends the call's block
    // (NonReturningCallRewriter). It lowers to Wasm's unreachable.
    public sealed record NeverRuns : CilOperand
    {
        // The stop in place of code that only values the program never has would run (WithheldCodeCutter). The finished
        // program is checked again for a value that leads to it.
        public bool RuledOut { get; init; }

        // The class no object of which was found, where that is what rules the code out. The stop stands after a load of a
        // field of it, which goes once nothing uses the value.
        public EntityKey? Unmade { get; init; }
    }

    // A calli's signature. An unmanaged one (delegate* unmanaged) calls native code through the
    // C ABI, with its arguments lowered as a DllImport's (issue 226).
    public sealed record CallSite(MethodSignatureModel Signature, bool Unmanaged = false) : CilOperand;
    public sealed record NumericConversion(
        int BitWidth,
        bool DestinationUnsigned,
        bool Checked,
        bool SourceUnsigned,
        bool Native) : CilOperand;
    public sealed record UserString(string Value) : CilOperand;
    // An array initializer's field RVA data, kept with its field so the bytes are placed in static
    // data and copied from there.
    public sealed record ArrayInitializerData(FieldInstanceModel Field) : CilOperand
    {
        public ImmutableArray<byte> Value => Field.Definition.InitialData;
    }
    // Sixteen bytes, lowest first: a constant vector's value (LoadVector128), or a constant shuffle's byte lanes
    // (ShuffleConstant), where an index below 16 picks that byte of the vector and 16 a zero byte.
    public sealed record VectorBytes(long Low, long High) : CilOperand
    {
        public byte this[int index] => (byte)((index < 8 ? Low : High) >> (index % 8 * 8));
    }
    public sealed record ReadOnlySpanData(
        FieldInstanceModel Field,
        CliTypeIdentity SpanType,
        CliTypeIdentity ElementType,
        int ElementCount) : CilOperand;
}

public sealed record CilInstruction(
    int Offset,
    int NextOffset,
    CilOperation Operation,
    CilOperand Operand)
{
    public int? OriginalOffset { get; init; }

    // Where the instruction came from in the IL as read: a rewrite keeps it for everything it makes from an
    // instruction, so measures of the code left (the inliner's) count that instruction once.
    public int SourceOffset => OriginalOffset ?? Offset;

    // The IL offset whose sequence point the instruction reports in stack traces and the line table, when that is not
    // where it came from: a return folded into the branch to a shared epilogue reports the epilogue's, the method's
    // closing brace, while it still measures as the branch it replaced.
    public int? SequencePointOffset { get; init; }

    public int LineOffset => SequencePointOffset ?? SourceOffset;

    // Which call of the program as read a call is (CallSites), or 0 for a call made since: every copy of a call keeps
    // it, so the module encoder sees the calls the optimizer's copies of one call make as that one call. Only a call's
    // is read, and that of a test of a call's receiver (ClassTestWriter).
    public long CallSite { get; init; }

    // The methods whose bodies the inliner copied the instruction out of (InlineChain), or null for an instruction of
    // the body as the method was read. Every rewrite keeps it for what it makes from an instruction, as it keeps
    // CallSite, so the inliner knows the methods a call was inlined through. Only a call's is read.
    public InlineChain? InlinedFrom { get; init; }

    // A return that suspends a lowered runtime-async method (RuntimeAsyncBodyBuilder). It may leave the method's
    // protected blocks, and runs none of their handlers: desktop's suspension code runs outside every protected block
    // of the method (dotnet/runtime src/coreclr/jit/async.cpp, CreateSuspensionBlock). Only the lowering makes one; a
    // return inside a protected block of any other body is invalid IL, which the validator names.
    public bool Suspends { get; init; }
}

public sealed record CilMethodBody(
    MethodDefinitionModel Method,
    int MaxStack,
    ImmutableArray<CliValueKind> Locals,
    ImmutableArray<CilInstruction> Instructions)
{
    // Decoded IL holds no switch: the decoder lowers each one to compare-and-branch tests (CilSwitchLowerer) and no
    // later pass makes one, so analyses, rewrites and emission handle none. Each instruction has its own offset, as the
    // rewrites that look instructions up by offset need. A body made otherwise fails where it is made, not in the pass
    // that first looks it up.
    public ImmutableArray<CilInstruction> Instructions { get; init => field = Validated(value); } =
        Validated(Instructions);

    // The instructions that are not nops: a nop emits nothing, being what a rewrite left of code it removed, so this is
    // the body's size wherever a bound weighs it.
    public int NonNopInstructionCount => Instructions.Count(static instruction => instruction.Operation != CilOperation.Nop);

    // Where a call of an async method lowered onto a frame (RuntimeAsyncBodyBuilder) can wait, in the order of the code.
    public ImmutableArray<SuspensionPoint> SuspensionPoints { get; init; } = [];

    public ArrayBoundsProof? ArrayBoundsProof { get; init; }

    public IntegerCheckProof? IntegerCheckProof { get; init; }

    // The element stores exception discovery need not check for ArrayTypeMismatchException; emission plans its own
    // checks on the final body with the same analysis.
    public ArrayStoreProof? ArrayStoreProof { get; init; }

    public MethodInstanceModel? MethodInstance { get; init; }

    // A class constructor whose this is a young object when it starts: every way the program reaches it passes an
    // object allocated since the last collection. Its stores into this before its first safepoint need not be
    // recorded for a collector with generations. It depends on the rest of the program, as a proof does.
    public bool YoungThisAtEntry { get; init; }

    // The arguments no caller passes null (a reference none passes null, a managed address every caller passes that of a
    // local, argument, static, array element or field), which the program's constant argument reducer found, deciding
    // their tests against null: the null-check proofs take them as non-null. It depends on the rest of the program, as
    // YoungThisAtEntry does.
    public ImmutableHashSet<int> NonNullArguments { get; init; } = [];

    // The fields (by definition) this body loads that hold no null wherever it can load them: every store the program
    // makes stores a reference that is not null, and every object or class is initialized before anything can read
    // them (NeverNullFieldProgramReducer). The null-check proofs take a load of one as non-null. It depends on the rest
    // of the program, as NonNullArguments does.
    public ImmutableHashSet<EntityKey> NonNullFields { get; init; } = [];

    // The methods (by canonical name) this body calls directly whose calls do nothing a later instruction could see but
    // return, and finish (EffectFreeCallProgramReducer): the dead value and dead loop passes may drop such a call whose
    // result nothing reads. It depends on the rest of the program, as NonNullFields does. Only the method optimizer
    // reads it, and the body that optimizer makes is what the unit fingerprint covers, so the set is not fingerprinted.
    public ImmutableHashSet<string> EffectFreeCallees { get; init; } = [];

    // The methods (by canonical name) whose bodies the inliner copied into this one, each where a call to it stood. A
    // reduction that specializes a method on what every call passes it (ConstantArgumentProgramReducer) takes these as
    // calls it cannot see: a later round may optimize this body again and leave the call in place, or inline a method
    // whose IL makes it, and the call then reaches the method's body with what this one passes.
    public ImmutableHashSet<string> InlinedMethods { get; init; } = [];

    // What inlining spent of the method's budget, which a later round, or a later optimization of a body a reduction
    // rewrote, goes on from; null until something is inlined.
    public InliningCost? Inlining { get; init; }

    public ImmutableArray<CliTypeIdentity> LocalSignatureTypes { get; init; } =
        [.. Locals.Select(CliTypeIdentity.FromStackKind)];

    public ImmutableArray<CilExceptionRegion> ExceptionRegions { get; init; } = [];

    // The locals the signature pins: each keeps what it holds alive until it is
    // overwritten, though the code reads it only once to take an address.
    public ImmutableHashSet<int> PinnedLocals { get; init; } = [];

    // The header's localsinit flag (C# sets it unless SkipLocalsInit applies): locals start zeroed
    // and localloc returns zeroed memory (ECMA-335 II.24.4.4, III.3.47).
    public bool InitializesLocals { get; init; }

    // Set when the method's IL names a member its declaring type lacks: the body then only throws
    // MissingMethodException or MissingFieldException, as .NET throws when it first compiles such a method.
    public MissingMemberReference? MissingMember { get; init; }

    // Set on the body the generic cycle cutoff gives an instance it does not compile.
    public GenericRecursionCut? GenericRecursion { get; init; }

    // Set on the body of an UnsafeAccessor whose shape has no defined result on .NET: it only throws
    // PlatformNotSupportedException, and NW1025 reports it at build time.
    public UndefinedUnsafeAccessor? UndefinedAccessor { get; init; }

    private static ImmutableArray<CilInstruction> Validated(ImmutableArray<CilInstruction> instructions)
    {
        if (instructions.IsDefault) return instructions;
        var increasing = true;
        var previous = int.MinValue;
        foreach (var instruction in instructions)
        {
            if (instruction.Operation == CilOperation.Switch)
            {
                throw new InvalidOperationException(
                    $"A method body holds a switch at IL_{instruction.Offset:x4}; switches are lowered when IL is decoded.");
            }
            increasing &= instruction.Offset > previous;
            previous = instruction.Offset;
        }
        // Offsets almost always increase, which makes them distinct without a set.
        if (!increasing)
        {
            var seen = new HashSet<int>();
            foreach (var instruction in instructions)
            {
                if (!seen.Add(instruction.Offset))
                {
                    throw new InvalidOperationException(
                        $"A method body holds two instructions at IL_{instruction.Offset:x4}; each instruction of a " +
                        "body has its own offset.");
                }
            }
        }
        return instructions;
    }

    // Set by a whole-program reduction whose rewrite the method optimizer should see: a body a reduction rewrote is
    // otherwise only proved again, not optimized (ReachableMethodAnalyzer).
    public bool OptimizesAgain { get; init; }

    // The attribute types of the queries that became a switch over the program's types that carry one: a type more that
    // carries one is a case more. The array has a type once for each such query.
    public ImmutableArray<CliTypeIdentity> AskedAttributes { get; init; } = [];

    // The members looked up by name whose answers the code has, those that were not found too.
    public ImmutableArray<AskedMember> AskedMembers { get; init; } = [];
}

public enum MissingMemberKind
{
    Method,
    Field,
    // A type the IL names that its assembly lacks.
    Type,
}

// A method instance the generic cycle cutoff did not compile: its body throws TypeLoadException with the message, and
// NW1021 reports it at build time, as Native AOT's IL3054 does.
public sealed record GenericRecursionCut(string Method, string Message);

// An UnsafeAccessor whose declared shape .NET leaves undefined: the accessor, and why its result is undefined.
public sealed record UndefinedUnsafeAccessor(string Method, string Reason);

// A member a method's IL names that its resolved declaring type lacks, or a type its assembly lacks: the member or
// type as the reference names it, where the method names it, and the NW1016 message that reports it.
public sealed record MissingMemberReference(MissingMemberKind Kind, string Member, string Method, int IlOffset,
    string Message)
{
    // For a missing type, the assembly the reference names.
    public string? Assembly { get; init; }

    // The message .NET's MissingMethodException, MissingFieldException or TypeLoadException carries for it.
    public string ExceptionMessage => Kind switch
    {
        MissingMemberKind.Method => $"Method not found: '{Member}'.",
        MissingMemberKind.Field => $"Field not found: '{Member}'.",
        _ => $"Could not load type '{Member}' from assembly '{Assembly}'.",
    };

    // The exception a call of the method throws.
    public string ExceptionType => Kind switch
    {
        MissingMemberKind.Method => "System.MissingMethodException",
        MissingMemberKind.Field => "System.MissingFieldException",
        _ => "System.TypeLoadException",
    };
}

public enum CilExceptionRegionKind
{
    Catch,
    Filter,
    Finally,
    Fault,
}

public sealed record CilExceptionRegion(
    CilExceptionRegionKind Kind,
    int TryOffset,
    int TryLength,
    int HandlerOffset,
    int HandlerLength,
    EntityKey? CatchType,
    int? FilterOffset)
{
    // Definition keys alone cannot distinguish constructed exception types.
    public CliTypeIdentity? CatchTypeIdentity { get; init; }

    // A catch that takes part in the first pass of exception dispatch only while this local is zero. While it is
    // nonzero the search passes the protected block by, as if it had no handler, and the handler, which then ends in
    // a rethrow, runs as the exception unwinds through the block: runtime async's catch in a direct call, where it
    // only puts its caller's state back, as desktop's direct call has no handler there.
    public int? PassThroughLocal { get; init; }

    // Whether the instruction at an offset runs inside the try.
    public bool Protects(int offset) => offset >= TryOffset && offset < TryOffset + TryLength;

    // Whether the instruction at an offset is the handler's.
    public bool Handles(int offset) => offset >= HandlerOffset && offset < HandlerOffset + HandlerLength;
}

public static class SupportedCil
{
    public static ImmutableArray<CilOperation> Operations { get; } =
        [.. Enum.GetValues<CilOperation>()];
}
