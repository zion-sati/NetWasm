// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How Marshal.StructureToPtr and PtrToStructure convert a delegate field. They know the structure only at run time, so its
// descriptor names, for each delegate field, the marshaller of the field's type, which the compiler makes a type the program
// creates. A program that only writes structures has no code that reads them, and the other way round.

namespace System.Runtime.InteropServices
{
    internal abstract class NativeDelegateMarshaller
    {
        internal abstract IntPtr ToNative(object target);

        internal abstract object ToManaged(IntPtr pointer);
    }

    internal sealed class NativeDelegateMarshaller<TDelegate> : NativeDelegateMarshaller where TDelegate : Delegate
    {
        internal override IntPtr ToNative(object target) => Marshal.GetFunctionPointerForDelegate((TDelegate)target);

        internal override object ToManaged(IntPtr pointer) => Marshal.GetDelegateForFunctionPointer<TDelegate>(pointer);
    }
}
