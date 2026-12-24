// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// The CoreLib members a marshalling stub calls and the handle fields it reads and writes, resolved once per compilation
// and only when a stub is built.
internal sealed class NativeMarshallingMembers
{
    public const string SafeHandleName = "System.Runtime.InteropServices.SafeHandle";
    public const string CriticalHandleName = "System.Runtime.InteropServices.CriticalHandle";
    public const string HandleRefName = "System.Runtime.InteropServices.HandleRef";

    // What needs the types, for a program whose assemblies lack them.
    public const string Feature = "a P/Invoke that marshals a string, array or struct";

    private const string StubHelpersName = "System.StubHelpers.StubHelpers";
    private const string Utf8StringName = "System.Runtime.InteropServices.NativeUtf8String";
    private const string AnsiCharMarshalerName = "System.StubHelpers.AnsiCharMarshaler";

    private readonly IFieldRepository _fields;
    private readonly Lazy<ITypeFinder> _types;
    private readonly Lazy<MethodInstanceModel> _safeHandleAddRef;
    private readonly Lazy<MethodInstanceModel> _safeHandleRelease;
    private readonly Lazy<MethodInstanceModel> _keepAlive;
    private readonly Lazy<MethodInstanceModel> _handleRefHandle;
    private readonly Lazy<MethodInstanceModel> _handleRefWrapper;
    private readonly Lazy<MethodInstanceModel> _arrayData;
    private readonly Lazy<MethodInstanceModel> _ansiCharToNative;
    private readonly Lazy<MethodInstanceModel> _ansiCharToManaged;
    private readonly Lazy<MethodInstanceModel> _stringToUtf8;
    private readonly Lazy<MethodInstanceModel> _freeNative;
    private readonly Lazy<MethodInstanceModel> _stringPinnableReference;
    private readonly Lazy<MethodInstanceModel> _ptrToStringUtf8;
    private readonly Lazy<MethodInstanceModel> _ptrToStringUtf16;
    private readonly Lazy<MethodInstanceModel> _stringToUtf16;
    private readonly Lazy<MethodInstanceModel> _structArraySpace;
    private readonly Lazy<MethodInstanceModel> _delegateToPointer;
    private readonly Lazy<MethodInstanceModel> _pointerToDelegate;
    private readonly Lazy<NativeHandleFields> _handleFields;

    public NativeMarshallingMembers(
        ITypeFinderFactory types,
        MetadataCompilationSnapshot snapshot,
        INativeMarshallingMethodFinder methods,
        IFieldRepository fields)
    {
        _fields = fields;
        _types = new(() => types.Create(snapshot));
        _safeHandleAddRef = new(() => methods.Find(StubHelpersName, "SafeHandleAddRef"));
        _safeHandleRelease = new(() => methods.Find(StubHelpersName, "SafeHandleRelease"));
        _keepAlive = new(() => methods.Find("System.GC", "KeepAlive"));
        _handleRefHandle = new(() => methods.Find(HandleRefName, "get_Handle"));
        _handleRefWrapper = new(() => methods.Find(HandleRefName, "get_Wrapper"));
        _arrayData = new(() => methods.Find("System.Runtime.InteropServices.MemoryMarshal", "GetArrayDataReference", genericArity: 0));
        _handleFields = new(() => new(Field(SafeHandleName, "handle"), Field(CriticalHandleName, "handle")));
        _ansiCharToNative = new(() => methods.Find(AnsiCharMarshalerName, "ConvertToNative"));
        _ansiCharToManaged = new(() => methods.Find(AnsiCharMarshalerName, "ConvertToManaged"));
        _stringToUtf8 = new(() => methods.Find(Utf8StringName, "StringToCoTaskMemUTF8"));
        _stringToUtf16 = new(() => methods.Find("System.Runtime.InteropServices.Marshal", "StringToCoTaskMemUni"));
        _structArraySpace = new(() => methods.Find(StubHelpersName, "AllocateSpaceForUnmanagedElements"));
        _delegateToPointer = new(() => methods.Find("System.Runtime.InteropServices.Marshal", "GetFunctionPointerForDelegate", genericArity: 1));
        _pointerToDelegate = new(() => methods.Find("System.Runtime.InteropServices.Marshal", "GetDelegateForFunctionPointer", genericArity: 1));
        _freeNative = new(() => methods.Find("System.Runtime.InteropServices.Marshal", "FreeCoTaskMem"));
        _stringPinnableReference = new(() => methods.Find("System.String", "GetPinnableReference"));
        _ptrToStringUtf8 = new(() => methods.Find(Utf8StringName, "PtrToStringUTF8"));
        _ptrToStringUtf16 = new(() => methods.Find("System.Runtime.InteropServices.Marshal", "PtrToStringUni", parameterCount: 1));
    }

    // StubHelpers.SafeHandleAddRef(SafeHandle, ref bool) and SafeHandleRelease(SafeHandle).
    public MethodInstanceModel SafeHandleAddRef => _safeHandleAddRef.Value;
    public MethodInstanceModel SafeHandleRelease => _safeHandleRelease.Value;

    // GC.KeepAlive(object).
    public MethodInstanceModel KeepAlive => _keepAlive.Value;

    // HandleRef's Handle and Wrapper getters.
    public MethodInstanceModel HandleRefHandle => _handleRefHandle.Value;
    public MethodInstanceModel HandleRefWrapper => _handleRefWrapper.Value;

    // MemoryMarshal.GetArrayDataReference(Array): the first element's address, also for an empty array.
    public MethodInstanceModel ArrayDataReference => _arrayData.Value;

    // AnsiCharMarshaler.ConvertToNative(char, bool bestFit, bool throwOnUnmappableChar) and ConvertToManaged(byte).
    public MethodInstanceModel AnsiCharToNative => _ansiCharToNative.Value;
    public MethodInstanceModel AnsiCharToManaged => _ansiCharToManaged.Value;

    // NativeUtf8String.StringToCoTaskMemUTF8(string) and Marshal.FreeCoTaskMem(IntPtr): a string argument's UTF-8 copy, and its release.
    public MethodInstanceModel StringToUtf8 => _stringToUtf8.Value;
    public MethodInstanceModel FreeNative => _freeNative.Value;

    // Marshal.StringToCoTaskMemUni(string): a string by reference's UTF-16 copy.
    public MethodInstanceModel StringToUtf16 => _stringToUtf16.Value;

    // StubHelpers.AllocateSpaceForUnmanagedElements(Array, nuint elementSize): a struct array's zeroed native copy.
    public MethodInstanceModel StructArraySpace => _structArraySpace.Value;

    // String.GetPinnableReference(): a UTF-16 string argument's first character, which the stub pins.
    public MethodInstanceModel StringPinnableReference => _stringPinnableReference.Value;

    // NativeUtf8String.PtrToStringUTF8(IntPtr) and Marshal.PtrToStringUni(IntPtr): a string result decoded from its native buffer.
    public MethodInstanceModel PtrToStringUtf8 => _ptrToStringUtf8.Value;
    public MethodInstanceModel PtrToStringUtf16 => _ptrToStringUtf16.Value;

    // Marshal.GetFunctionPointerForDelegate<TDelegate>(TDelegate) and GetDelegateForFunctionPointer<TDelegate>(IntPtr), open.
    public MethodInstanceModel DelegateToPointer => _delegateToPointer.Value;
    public MethodInstanceModel PointerToDelegate => _pointerToDelegate.Value;

    // The handle fields of SafeHandle and CriticalHandle.
    public NativeHandleFields HandleFields => _handleFields.Value;

    private FieldInstanceModel Field(string typeName, string name)
    {
        var type = _types.Value.FindType(typeName, Feature);
        var field = type.Fields.Select(_fields.GetField)
            .ContractMember(field => field.Name == name && !field.IsStatic, typeName, name, "as an instance field");
        return new(field, CliTypeIdentity.FromDefinition(type), field.SignatureType);
    }
}

// The handle field of each handle family.
internal sealed record NativeHandleFields(FieldInstanceModel Safe, FieldInstanceModel Critical)
{
    public FieldInstanceModel For(HandleKind kind) => kind == HandleKind.Safe ? Safe : Critical;
}

// The handle families desktop .NET's runtime marshalling passes as their handle value.
internal enum HandleKind
{
    Safe,
    Critical,
}
