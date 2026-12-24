// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce resources;
// only the strings this namespace references are included.

namespace System.Runtime.InteropServices
{
    internal static class SR
    {
        internal static string Arg_COMException => global::System.SR.UsingResourceKeys() ? "Arg_COMException" : "Unexpected HRESULT has been returned from a call to a COM component.";

        internal static string Arg_ExternalException => global::System.SR.UsingResourceKeys() ? "Arg_ExternalException" : "External component has thrown an exception.";

        internal static string Argument_NeedNonGenericType => global::System.SR.UsingResourceKeys() ? "Argument_NeedNonGenericType" : "The specified Type must not be a generic type.";
        internal static string Arg_MustBeDelegate => global::System.SR.UsingResourceKeys() ? "Arg_MustBeDelegate" : "Type must derive from Delegate or MulticastDelegate.";
        internal static string Argument_NeedNonGenericObject => global::System.SR.UsingResourceKeys() ? "Argument_NeedNonGenericObject" : "The specified object must not be an instance of a generic type.";
        internal static string Argument_StructMustNotBeValueClass => global::System.SR.UsingResourceKeys() ? "Argument_StructMustNotBeValueClass" : "The structure must not be a value class.";
        internal static string Argument_MustHaveLayoutOrBeBlittable => global::System.SR.UsingResourceKeys() ? "Argument_MustHaveLayoutOrBeBlittable" : "The specified structure must be blittable or have layout information.";
        // NetWasm: upstream's Arg_CannotMarshal, Argument_OffsetOfFieldNotFound and
        // StructMarshalling_MissingInteropData name the type, which would publish every type's name.
        internal static string Arg_CannotMarshal => global::System.SR.UsingResourceKeys() ? "Arg_CannotMarshal" : "The type cannot be marshaled as an unmanaged structure; no meaningful size or offset can be computed.";
        internal static string Argument_OffsetOfFieldNotFound => global::System.SR.UsingResourceKeys() ? "Argument_OffsetOfFieldNotFound" : "Field passed in is not a marshaled member of the type.";
        internal static string StructMarshalling_MissingInteropData => global::System.SR.UsingResourceKeys() ? "StructMarshalling_MissingInteropData" : "The type is missing structure marshalling data because the compiled program neither names nor allocates it.";
        internal static string PlatformNotSupported_StructMarshallingConversion => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_StructMarshallingConversion" : "Structure marshalling of this field is not available on this NetWasm platform.";
        internal static string PlatformNotSupported_StructMarshallingDelegate => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_StructMarshallingDelegate" : "Structure marshalling converts a delegate field only when its type is a delegate type that native code can call.";
        internal static string Argument_WrongSizeArrayInNativeStruct => global::System.SR.UsingResourceKeys() ? "Argument_WrongSizeArrayInNativeStruct" : "Type could not be marshaled because the length of an embedded array instance does not match the declared length in the layout.";
        internal static string InvalidOperation_SafeHandleFieldsNotAllowed => global::System.SR.UsingResourceKeys() ? "InvalidOperation_SafeHandleFieldsNotAllowed" : "Structures containing SafeHandle fields are not allowed in this operation.";
        internal static string NotSupported_SafeHandleField => global::System.SR.UsingResourceKeys() ? "NotSupported_SafeHandleField" : "SafeHandle fields cannot be created from an unmanaged handle.";
        internal static string NotSupported_CriticalHandleField => global::System.SR.UsingResourceKeys() ? "NotSupported_CriticalHandleField" : "CriticalHandle fields cannot be created from an unmanaged handle.";
        // NetWasm: upstream's message names the type and its assembly.
        internal static string TypeLoad_InvalidFormat => global::System.SR.UsingResourceKeys() ? "TypeLoad_InvalidFormat" : "Could not load the type because the format is invalid.";
        // NetWasm: upstream's message names the field and type.
        internal static string Marshaler_UnmarshalableField => global::System.SR.UsingResourceKeys() ? "Marshaler_UnmarshalableField" : "Cannot marshal a field of the structure: Invalid managed/unmanaged type combination.";
        // NetWasm: upstream's Activator_CannotCreateInstance names the type.
        internal static string Activator_NoParameterlessConstructor => global::System.SR.UsingResourceKeys() ? "Activator_NoParameterlessConstructor" : "Cannot dynamically create an instance of the type. Reason: No parameterless constructor defined.";
        internal static string Arg_MustBeDecimal => global::System.SR.UsingResourceKeys() ? "Arg_MustBeDecimal" : "Object must be of type Decimal.";
        internal static string Arg_MustBeInt32 => global::System.SR.UsingResourceKeys() ? "Arg_MustBeInt32" : "Object must be of type Int32.";
        internal static string Arg_MustBeNFloat => global::System.SR.UsingResourceKeys() ? "Arg_MustBeNFloat" : "Object must be of type NFloat.";
        internal static string ArgumentException_NotIsomorphic => global::System.SR.UsingResourceKeys() ? "ArgumentException_NotIsomorphic" : "Object contains references.";
        internal static string Argument_StructArrayTooLarge => global::System.SR.UsingResourceKeys() ? "Argument_StructArrayTooLarge" : "Array size exceeds addressing limitations.";
        internal static string Marshaler_StringTooLong => global::System.SR.UsingResourceKeys() ? "Marshaler_StringTooLong" : "Marshaler restriction: Excessively long string.";
        internal static string IndexOutOfRange_ArrayWithOffset => global::System.SR.UsingResourceKeys() ? "IndexOutOfRange_ArrayWithOffset" : "ArrayWithOffset: offset exceeds array size.";
        internal static string Arg_BufferTooSmall => global::System.SR.UsingResourceKeys() ? "Arg_BufferTooSmall" : "Not enough space available in the buffer.";
        internal static string ArgumentOutOfRange_AddressSpace => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_AddressSpace" : "The number of bytes cannot exceed the virtual address space on a 32 bit machine.";
        internal static string ArgumentOutOfRange_UIntPtrMax => global::System.SR.UsingResourceKeys() ? "ArgumentOutOfRange_UIntPtrMax" : "The length of the buffer must be less than the maximum UIntPtr value for your platform.";
        internal static string Argument_InvalidOffLen => global::System.SR.UsingResourceKeys() ? "Argument_InvalidOffLen" : "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";
        internal static string InvalidOperation_MustCallInitialize => global::System.SR.UsingResourceKeys() ? "InvalidOperation_MustCallInitialize" : "You must call Initialize on this object instance before using it.";
        internal static string PlatformNotSupported_ComInterop => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ComInterop" : "COM Interop is not supported on this platform.";

        internal static string Delegate_GarbageCollected => global::System.SR.UsingResourceKeys() ? "Delegate_GarbageCollected" : "The corresponding delegate has been garbage collected. Please make sure the delegate is still referenced by managed code when you are using the marshalled native function pointer.";

        // NetWasm strings for its interop boundaries.
        internal static string PlatformNotSupported_ArrayElementAddress => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_ArrayElementAddress" : "NetWasm resolves element addresses of non-generic arrays only for primitive element types; use UnsafeAddrOfPinnedArrayElement<T>.";
        internal static string PlatformNotSupported_Prelink => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_Prelink" : "NetWasm binds native imports when it compiles the application, so there is nothing to prelink at run time.";
        internal static string PlatformNotSupported_TypeGuid => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_TypeGuid" : "Type GUID and ProgID discovery reads type metadata through reflection, which NetWasm does not support.";
        internal static string PlatformNotSupported_DelegateMarshalling => global::System.SR.UsingResourceKeys() ? "PlatformNotSupported_DelegateMarshalling" : "NetWasm does not convert between delegates and native function pointers at run time.";

        internal static string ComVariant_SafeArray_PlatformNotSupported => global::System.SR.UsingResourceKeys() ? "ComVariant_SafeArray_PlatformNotSupported" : "ComVariants containing SAFEARRAYs are not supported on this platform";
        internal static string ComVariant_SizeMustMatchVariantSize => global::System.SR.UsingResourceKeys() ? "ComVariant_SizeMustMatchVariantSize" : "Size of {0} should be the same size as the value specified by {1}";
        internal static string ComVariant_TypeIsNotSupportedType => global::System.SR.UsingResourceKeys() ? "ComVariant_TypeIsNotSupportedType" : "Variant type '{0}' is not one of the supported variant types for this operation: [{1}]";
        internal static string ComVariant_VT_DECIMAL_NotSupported_CreateRaw => global::System.SR.UsingResourceKeys() ? "ComVariant_VT_DECIMAL_NotSupported_CreateRaw" : "VT_DECIMAL is not supported in CreateRaw. Use the Create method.";
        internal static string ComVariant_VT_DECIMAL_NotSupported_RawDataRef => global::System.SR.UsingResourceKeys() ? "ComVariant_VT_DECIMAL_NotSupported_RawDataRef" : "VT_DECIMAL is not supported in GetRawDataRef. Use the As method.";
        internal static string ComVariant_VT_VARIANT_In_Variant => global::System.SR.UsingResourceKeys() ? "ComVariant_VT_VARIANT_In_Variant" : "VT_VARIANT is not supported in variants.";
        internal static string UnsupportedType => global::System.SR.UsingResourceKeys() ? "UnsupportedType" : "Unsupported type";
        internal static string Arg_EntryPointNotFoundExceptionParameterizedNoLibrary => global::System.SR.UsingResourceKeys() ? "Arg_EntryPointNotFoundExceptionParameterizedNoLibrary" : "Unable to find an entry point named '{0}' in native library.";
        internal static string InvalidOperation_CannotRegisterSecondResolver => global::System.SR.UsingResourceKeys() ? "InvalidOperation_CannotRegisterSecondResolver" : "A resolver is already set for the assembly.";
        // NetWasm: native libraries are linked when the program is built, so none loads while it runs.
        internal static string DllNotFound_NetWasm => global::System.SR.UsingResourceKeys() ? "DllNotFound_NetWasm" : "Unable to load shared library '{0}': native libraries are linked into the program when it is built, and none can be loaded while it runs.";
        internal static string Arg_InvalidComObjectException => global::System.SR.UsingResourceKeys() ? "Arg_InvalidComObjectException" : "Attempt has been made to use a COM object that does not have a backing class factory.";
        internal static string Arg_InvalidOleVariantTypeException => global::System.SR.UsingResourceKeys() ? "Arg_InvalidOleVariantTypeException" : "Specified OLE variant was invalid.";
        internal static string Arg_MarshalDirectiveException => global::System.SR.UsingResourceKeys() ? "Arg_MarshalDirectiveException" : "Marshaling directives are invalid.";
        internal static string Arg_SafeArrayRankMismatchException => global::System.SR.UsingResourceKeys() ? "Arg_SafeArrayRankMismatchException" : "Specified array was not of the expected rank.";
        internal static string Arg_SafeArrayTypeMismatchException => global::System.SR.UsingResourceKeys() ? "Arg_SafeArrayTypeMismatchException" : "Specified array was not of the expected type.";
        internal static string Format(string format, object? arg0) =>
            global::System.SR.Format(format, arg0);

        internal static string Format(string format, object? arg0, object? arg1) =>
            global::System.SR.Format(format, arg0, arg1);

        internal static string Format(string format, object? arg0, object? arg1, object? arg2) =>
            global::System.SR.Format(format, arg0, arg1, arg2);
    }
}
