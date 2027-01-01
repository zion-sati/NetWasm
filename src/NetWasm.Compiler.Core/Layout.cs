// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Core;

public readonly record struct ObjectLayout(
    ProgramNumber TypeId,
    int Size,
    ImmutableArray<int> ReferenceOffsets)
{
    public ObjectLayout(int typeId, int size, ImmutableArray<int> referenceOffsets)
        : this(new ProgramNumber(ProgramNumberKind.Type, typeId), size, referenceOffsets)
    {
    }

    // The layout compiler numbers the types in preorder of their base types, so
    // the ids from TypeId through LastSubtypeId are this type and the types
    // derived from it. Zero where no numbering gave the layout one.
    public ProgramNumber LastSubtypeId { get; init; } = new(ProgramNumberKind.LastSubtype, 0);
}
public readonly record struct ValueLayout(
    CliTypeIdentity Type,
    int Size,
    int Alignment,
    ImmutableArray<int> ReferenceOffsets)
{
    public ImmutableArray<int> ByReferenceOffsets { get; init; } = [];
    public bool ContainsReferences => !ReferenceOffsets.IsEmpty;
}
public readonly record struct FieldLayout(int Offset)
{
    public int Size { get; init; } = sizeof(int);
    public CliTypeIdentity? Type { get; init; }
}
public readonly record struct StaticFieldLayout(ProgramNumber Address)
{
    public StaticFieldLayout(int address)
        : this(new ProgramNumber(ProgramNumberKind.StaticField, address))
    {
    }

    // Whatever the field's address becomes in a later program, that program's layout aligns it too.
    public bool IsAligned(int alignment) => Address.Value % alignment == 0;
}
public readonly record struct StringLayout(ProgramNumber Address, int Length, int DataOffset)
{
    public StringLayout(int address, int length, int dataOffset)
        : this(new ProgramNumber(ProgramNumberKind.StringLiteral, address), length, dataOffset)
    {
    }
}
public enum ManagedExceptionKind
{
    NullReference,
    IndexOutOfRange,
    DivideByZero,
    Overflow,
    InvalidCast,
    OutOfMemory,
    Argument,
    ArgumentNull,
    ArgumentOutOfRange,
    ArrayTypeMismatch,
    JSException,
    InvalidOperation,
    NotSupported,
    // A JavaScript import failed: a JSException carrying what it threw or rejected with, which the host holds for it.
    JSImportFailure,
    // Not an exception: a call met an object, delegate or function pointer whose type the compiler's analysis ruled
    // out at that call, which only code outside a documented contract can cause (docs/spec-deviations.md). Its getter
    // reports the stop, and managed.throw then traps (RuntimeExceptionGetters.Stops).
    DispatchMiss,
}
// A type's runtime registration: its object layout's reference offsets, in bytes, and the type
// IDs a cast to it accepts.
public readonly record struct TypeDescriptorLayout(
    EntityKey Type,
    ProgramNumber TypeId,
    int BaseTypeId,
    int ObjectSize,
    ImmutableArray<int> ReferenceOffsets,
    MethodInstanceModel? Finalizer)
{
    public TypeDescriptorLayout(EntityKey type, int typeId, int baseTypeId, int objectSize, ImmutableArray<int> referenceOffsets,
        MethodInstanceModel? finalizer)
        : this(type, new ProgramNumber(ProgramNumberKind.Type, typeId), baseTypeId, objectSize, referenceOffsets, finalizer)
    {
    }

    public ImmutableArray<int> AssignableTypeIds { get; init; } = [];
    public bool IsInterface { get; init; }
}
public readonly record struct ConstructedTypeDescriptorLayout(
    CliTypeIdentity Type,
    ProgramNumber TypeId,
    int BaseTypeId,
    int ObjectSize,
    ImmutableArray<int> ReferenceOffsets,
    MethodInstanceModel? Finalizer)
{
    public ConstructedTypeDescriptorLayout(CliTypeIdentity type, int typeId, int baseTypeId, int objectSize,
        ImmutableArray<int> referenceOffsets, MethodInstanceModel? finalizer)
        : this(type, new ProgramNumber(ProgramNumberKind.Type, typeId), baseTypeId, objectSize, referenceOffsets, finalizer)
    {
    }

    public ImmutableArray<int> AssignableTypeIds { get; init; } = [];
    public bool IsInterface { get; init; }
}
public readonly record struct ValueTypeDescriptorLayout(
    CliTypeIdentity Type,
    ProgramNumber TypeId,
    int Size,
    int BoxedPayloadOffset,
    ImmutableArray<int> ReferenceOffsets)
{
    public ValueTypeDescriptorLayout(CliTypeIdentity type, int typeId, int size, int boxedPayloadOffset, ImmutableArray<int> referenceOffsets)
        : this(type, new ProgramNumber(ProgramNumberKind.Type, typeId), size, boxedPayloadOffset, referenceOffsets)
    {
    }
}
public readonly record struct MetadataTypeDescriptorLayout(
    CliTypeIdentity Type,
    ProgramNumber TypeId)
{
    public MetadataTypeDescriptorLayout(CliTypeIdentity type, int typeId)
        : this(type, new ProgramNumber(ProgramNumberKind.Type, typeId))
    {
    }

    // A generic parameter's declared name (T), which its scoped identity does not carry.
    public string? GenericParameterName { get; init; }
}

public interface ITargetLayout
{
    WasmTargetLayout Target { get; }
}

public interface IValueLayoutProvider
{
    ValueLayout GetValueLayout(CliTypeIdentity type);
}

public interface ITypeLayoutProvider
{
    ObjectLayout GetObjectLayout(CliTypeIdentity type);
    bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout);
    ObjectLayout GetObjectLayout(EntityKey type);
    ProgramNumber StringTypeId { get; }
    ProgramNumber TypeTypeId { get; }
}

public interface IInstanceFieldLayoutProvider
{
    FieldLayout GetFieldLayout(FieldInstanceModel field);
    FieldLayout GetFieldLayout(EntityKey field);
}

public interface IStaticFieldLayoutProvider
{
    StaticFieldLayout GetStaticFieldLayout(EntityKey field);
    StaticFieldLayout GetStaticFieldLayout(FieldInstanceModel field);
}

/// <summary>Static Type objects that lie Size bytes apart.</summary>
public readonly record struct TypeObjectRun(int Address, int Count, int Size);

// The table of what shared arrays convert to by their element, and how many entries follow its shapes.
public sealed record SharedArrayTargetTable(int Address, int Count);

public interface IStaticDataLayout
{
    StringLayout GetStringLayout(string value);
    int StaticDataEnd { get; }
    // The static roots, which the runtime initializer registers (StaticRootTableBuilder); 0 in a program without any.
    int StaticRootTableAddress { get; }
    ImmutableArray<DataSegment> DataSegments { get; }
    // The runtime type table: every registered type's runtime information, which the runtime
    // decodes once at startup and CoreLib reads in place.
    ProgramNumber TypeTableAddress => new(ProgramNumberKind.TypeTable, 0);
    // Memory that nothing reads once the runtime's setup is done, so a startup snapshot leaves its contents out.
    ImmutableArray<MemoryRegion> SetupOnlyMemory => [];

    // Each type's static Type object by canonical name, which typeof uses
    // instead of asking the runtime.
    IEntryLookup<string, ProgramNumber> TypeObjectAddresses => Lookups.NoEntries<string, ProgramNumber>();

    // The static Type objects, which the runtime initializer registers a run at a time.
    ImmutableArray<TypeObjectRun> TypeObjectRuns => [];
    // A word the runtime initializer fills with the address of the runtime's
    // Type object cache, indexed by type id; none when no GetType needs it.
    ProgramNumber TypeObjectCacheAddress => new(ProgramNumberKind.TypeObjectCache, 0);
    // The shared arrays' cast table, which the runtime initializer registers (SharedArrayShapes): the shared type ids
    // by shape, then SharedArrayTargetCount entries; 0 in a program that allocates no shared array.
    int SharedArrayTargetsAddress => 0;
    int SharedArrayTargetCount => 0;
    // The static strings, each at the next object alignment after the one before: where the first starts and the last
    // ends; both 0 in a program without any.
    ProgramNumber StringLiteralsStart => new(ProgramNumberKind.StringLiteralsStart, 0);
    ProgramNumber StringLiteralsEnd => new(ProgramNumberKind.StringLiteralsEnd, 0);
}

public interface IMemberDescriptorLayout
{
    ProgramNumber GetDescriptorAddress(MethodInstanceModel method);
    ProgramNumber GetDescriptorAddress(FieldInstanceModel field);
    int DeclaringTypeIdOffset { get; }
    int RequiresDeclaringTypeOffset { get; }
}

public interface IRuntimeObjectLayout
{
    int StringLengthOffset { get; }
    int StringDataOffset { get; }
    int ArrayLengthOffset { get; }
    int ArrayDataPointerOffset { get; }
    int ArrayElementTypeIdOffset { get; }
    int DelegateTargetOffset { get; }
    int DelegateMethodIdOffset { get; }
    int DelegateInvocationListOffset { get; }
    int DelegateInvocationCountOffset { get; }
}

public readonly record struct RectangularArrayLayout(
    int RankOffset,
    int ShapePointerOffset,
    int ObjectSize,
    int DimensionSize,
    int DimensionLengthOffset)
{
    public static RectangularArrayLayout Create(
        WasmTargetLayout target,
        int elementTypeIdOffset)
    {
        ArgumentNullException.ThrowIfNull(target);
        var rankOffset = WasmTargetLayout.Align(
            elementTypeIdOffset + sizeof(int),
            sizeof(int));
        var shapePointerOffset = WasmTargetLayout.Align(
            rankOffset + sizeof(int),
            target.ObjectReferenceAlignment);
        return new(
            rankOffset,
            shapePointerOffset,
            WasmTargetLayout.Align(
                shapePointerOffset + target.ObjectReferenceSize,
                target.ObjectReferenceAlignment),
            sizeof(int) * 2,
            0);
    }

    // The shape holds each dimension's length and stride, then the lower
    // bounds, which stay zero in an array allocated without bounds.
    public int LowerBoundOffset(int rank, int dimension) => rank * DimensionSize + dimension * sizeof(int);
}

public interface IRectangularArrayLayoutProvider
{
    RectangularArrayLayout Provide();
}

public interface IManagedExceptionObjectProvider
{
    ProgramNumber GetExceptionObject(ManagedExceptionKind kind);
}

public interface ITypeDescriptorSource
{
    ImmutableArray<TypeDescriptorLayout> TypeDescriptors { get; }
    ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors { get; }

    // The same types with their numbers. Code that only lists them reads these: of a type that an edit added, a list has no more.
    ImmutableArray<MetadataTypeDescriptorLayout> ConstructedTypes =>
        [.. ConstructedTypeDescriptors.Select(static type => new MetadataTypeDescriptorLayout(type.Type, type.TypeId))];
    ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors { get; }
    ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors => [];
}

public sealed record DataSegment(int Address, ImmutableArray<byte> Data);

public static class RuntimeAbi
{
    public const string ApplicationModule = "netwasm.application.v1";
    public const string ManagedFinalizerDispatcher = "netwasm.finalize";
    public const string RuntimeModule = "netwasm.runtime.v1";
    public const string HostModule = "netwasm.host.v1";
    // 2: scalar JSImports call their host functions directly.
    public const int HostInteropAbiVersion = 2;
    // Takes note that the task of an asynchronous export has completed.
    public const string HostTaskCompleted = "task_completed";
    // Gives a program the symbols file its host has read, or says that there is none.
    public const string HostSymbolsRead = "symbols_read";
    // Takes what a program writes to standard output or standard error.
    public const string HostOutputWrite = "output_write";
    public const string HostInteropStringLength = "interop_string_length";
    public const string HostInteropCopyStringUtf16 = "interop_copy_string_utf16";
    public const string HostInteropReleaseHandle = "interop_release_handle";
    public const string HostInteropReleaseSubscription = "interop_release_subscription";
    public const string RuntimeInitialize = "initialize";
    public const string RuntimeInitializeFinalization = "initialize_finalization";
    public const string RuntimeRegisterTypes = "register_types";
    public const string RuntimeTypeBaseId = "type_base_id";
    public const string RuntimeTypeIsAssignable = "type_is_assignable";
    public const string RuntimeRegisterStaticRoots = "register_static_roots";
    public const string RuntimeRootFrameEnter = "root_frame_enter";
    public const string RuntimeRootFrameLeave = "root_frame_leave";
    public const string RuntimeValueFrameEnter = "value_frame_enter";
    public const string RuntimeValueFrameEnterMapped = "value_frame_enter_mapped";
    public const string RuntimeValueFrameLeave = "value_frame_leave";
    public const string RuntimeValueFrameLeaveMapped = "value_frame_leave_mapped";
    public const string RuntimeStackTraceFrameEnter = "stack_trace_frame_enter";
    public const string RuntimeStackTraceFrameLocation = "stack_trace_frame_location";
    public const string RuntimeStackTraceFrameLeave = "stack_trace_frame_leave";
    public const string RuntimeStackTraceInitialize = "stack_trace_initialize";
    public const string RuntimeStackTraceRegisterSymbol = "stack_trace_register_symbol";
    // Names a stack-trace symbol anew: a hot-reload patch's, for the lines an edit moved or added.
    public const string RuntimeStackTraceRenameSymbol = "stack_trace_rename_symbol";
    public const string RuntimeExceptionFrameEnter = "exception_frame_enter";
    public const string RuntimeExceptionFrameLeave = "exception_frame_leave";
    public const string RuntimeExceptionFrameUnwind = "exception_frame_unwind";
    public const string RuntimeExceptionFrameTargetClause = "exception_frame_target_clause";
    public const string RuntimeExceptionFilterFramesLive = "exception_filter_frames_live";
    public const string RuntimeExceptionCatchSelect = "exception_catch_select";
    public const string RuntimeFrameMarkRoot = "frame_mark_root";
    public const string RuntimeFrameMarkValueCursor = "frame_mark_value_cursor";
    public const string RuntimeFrameMarkStackTrace = "frame_mark_stack_trace";
    public const string RuntimeFrameMarksRewind = "frame_marks_rewind";
    public const string RuntimeFramesUnwind = "frames_unwind";
    public const string RuntimeExceptionCellEnter = "exception_cell_enter";
    public const string RuntimeExceptionCellLeave = "exception_cell_leave";
    public const string RuntimeExceptionFrameSetEnvironment =
        "exception_frame_set_environment";
    public const string ManagedFilterDispatcher = "netwasm.filter";
    public const string RuntimeFinalizerSafepoint = "finalizer_safepoint";
    // What an entry the host calls again and again asks before it calls the runtime.
    public const string RuntimeFinalizersWaiting = "finalizers_waiting";
    public const string RuntimeIsInitialized = "is_initialized";
    public const string RuntimeStartupSnapshotWaiting = "startup_snapshot_waiting";
    public const string RuntimeBeginThrow = "begin_throw";
    public const string RuntimeBeginRethrow = "begin_rethrow";
    public const string RuntimeAllocate = "allocate";
    public const string RuntimeAllocateObject = "allocate_object";
    public const string RuntimeAllocationRun = "allocation_run";
    public const string RuntimeAllocationSlot = "allocation_slot";
    public const string RuntimeAllocationRunsEnabled = "allocation_runs_enabled";
    public const string RuntimeAllocateObjectFallback = "allocate_object_fallback";
    public const string RuntimeAllocateFinalizable = "allocate_finalizable";
    public const string RuntimeCollect = "collect";
    // The write barrier of a collector with generations: a reference was stored through this address, or into
    // the object or value that starts at it; and the same for a range of memory that received references.
    public const string RuntimeRecordReferenceWrite = "record_reference_write";
    public const string RuntimeRecordReferenceWrites = "record_reference_writes";
    // Qualification: stops the program when an access of this many bytes at this address is outside live memory. Only the
    // runtime's stress build has it.
    public const string RuntimeCheckedAccess = "checked_access";
    // The generation of an object: the oldest once it has survived a collection, 0 without generations.
    public const string RuntimeGcObjectGeneration = "gc_object_generation";
    // GC.Collect(0): a collection of the youngest generation alone, every object without generations.
    public const string RuntimeGcCollectYoung = "gc_collect_young";
    // The collections an embedder asks for when it is idle and once it has stayed quiet; the WASI event loop
    // asks for them as NetWasm's JavaScript hosts do.
    public const string RuntimeCollectWhenIdle = "collect_when_idle";
    public const string RuntimeCollectWhenQuiet = "collect_when_quiet";
    public const string RuntimeAllocateReferenceArray = "allocate_reference_array";
    public const string RuntimeAllocateValueArray = "allocate_value_array";
    public const string RuntimeAllocateUninitializedValueArray = "allocate_uninitialized_value_array";
    public const string RuntimeAllocateRectangularArray = "allocate_rectangular_array";
    public const string RuntimeAllocateBoundedRectangularArray = "allocate_bounded_rectangular_array";
    public const string RuntimeArrayRank = "array_rank";
    public const string RuntimeArrayGetLength = "array_get_length";
    public const string RuntimeArrayGetLowerBound = "array_get_lower_bound";
    public const string RuntimeArraySetValue = "array_set_value";
    public const string RuntimeObjectClone = "object_clone";
    public const string RuntimeArrayGetValue = "array_get_value";
    public const string RuntimeArrayCopy = "array_copy";
    public const string RuntimeArrayClear = "array_clear";
    public const string RuntimeArrayClone = "array_clone";
    public const string RuntimeAllocateString = "allocate_string";
    public const string RuntimeAllocateStringFromRun = "allocate_string_from_run";
    public const string RuntimeAllocateStringFallback = "allocate_string_fallback";
    public const string RuntimeGetTypeObject = "get_type_object";
    // Registers the types an edit of a running program added, and the interfaces it gave those it had.
    public const string RuntimeExtendTypes = "extend_types";
    // Whether two types are of the same number: itself or an enum of it.
    public const string RuntimeTypeSharesNumber = "type_shares_number";
    public const string RuntimeRegisterTypeObjects = "register_type_objects";
    public const string RuntimeRegisterSharedArrays = "register_shared_arrays";
    public const string RuntimeIsAssignableShared = "is_assignable_shared";
    public const string RuntimeArrayCopyShared = "array_copy_shared";
    public const string RuntimeArraySetValueShared = "array_set_value_shared";
    public const string RuntimeTypeObjectCache = "type_object_cache_address";
    public const string RuntimeHandleNew = "handle_new";
    public const string RuntimeHandleGet = "handle_get";
    public const string RuntimeHandleRelease = "handle_release";
    public const string RuntimeWeakHandleCreate = "weak_handle_new";
    public const string RuntimeWeakHandleGet = "weak_handle_get";
    public const string RuntimeWeakHandleSet = "weak_handle_set";
    public const string RuntimeWeakHandleRelease = "weak_handle_release";
    public const string RuntimeEphemeronHandleCreate = "ephemeron_handle_new";
    public const string RuntimeEphemeronHandleGetKey = "ephemeron_handle_get_key";
    public const string RuntimeEphemeronHandleGetValue = "ephemeron_handle_get_value";
    public const string RuntimeEphemeronHandleSetTargetToNull = "ephemeron_handle_set_target_to_null";
    public const string RuntimeEphemeronHandleSetValue = "ephemeron_handle_set_value";
    public const string RuntimeEphemeronHandleRelease = "ephemeron_handle_release";
    public const string RuntimeGcHandleCreate = "gc_handle_new";
    public const string RuntimeGcHandleGet = "gc_handle_get";
    public const string RuntimeGcHandleSet = "gc_handle_set";
    public const string RuntimeGcHandleRelease = "gc_handle_release";
    public const string RuntimeGcHandleAddress = "gc_handle_address";
    public const string RuntimeObjectContainsReferences = "object_contains_references";
    public const string RuntimeGcGetMetric = "gc_get_metric";
    public const string RuntimeGcMetricIsSupported = "gc_metric_is_supported";
    public const string RuntimeGcWaitForPendingFinalizers = "gc_wait_for_pending_finalizers";
    public const string RuntimeObjectIdentityHash = "object_identity_hash";
    public const string RuntimeBoxedValueClone = "boxed_value_clone";
    public const string RuntimeHelpersEquals = "runtime_helpers_equals";
    // The runtime half of a startup snapshot: setup evaluated while building, then what each instance does for itself.
    public const string RuntimeStartupSnapshotBegin = "startup_snapshot_begin";
    public const string RuntimeStartupSnapshotResume = "startup_snapshot_resume";
    public const string RuntimeRandomSeed = "random_seed";
    public const string RuntimeComponentReallocate = "component_realloc";
    public const string RuntimeComponentFree = "component_free";
    public const string RuntimeNativeAlloc = "native_alloc";
    public const string RuntimeNativeRealloc = "native_realloc";
    public const string RuntimeNativeFree = "native_free";
    public const string RuntimeNativeAlignedAlloc = "native_aligned_alloc";
    public const string RuntimeNativeAlignedRealloc = "native_aligned_realloc";
    public const string RuntimeNativeAlignedFree = "native_aligned_free";
    public const string RuntimeSuppressFinalize = "suppress_finalize";
    public const string RuntimeReRegisterForFinalize = "reregister_for_finalize";
    public const string RuntimeReportUnobservedTaskException = "report_unobserved_task_exception";
    public const string RuntimeReportUnhandledException = "report_unhandled_exception";
    public const string RuntimeReportDispatchMiss = "report_dispatch_miss";
    public const string RuntimeReportTerminalException = "report_terminal_exception_v2";
    public const string RuntimeCaptureManagedException = "capture_managed_exception_v1";
    public const string RuntimeRaiseTerminalException = "raise_terminal_exception";
    public const string RuntimeIsAssignable = "is_assignable";
    public const string RuntimeEndCatch = "end_catch";
}
