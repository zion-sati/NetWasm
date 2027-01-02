// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Why some code has a case for each of some types. A new reason needs a rule for what an added type does to it.</summary>
internal enum UnitTypeCaseReason
{
    // It is the function that serves every call of a virtual method.
    SharedVirtualCall,

    // It calls a virtual method and picks the method that answers in place.
    VirtualCall,

    // It makes a delegate of a virtual method, or a pointer to it.
    VirtualFunction,

    // It lists the types that RuntimeHelpers.GetUninitializedObject can make.
    UninitializedObjects,

    // It lists the static constructors that RuntimeHelpers.RunClassConstructor can run.
    StaticConstructors,

    // It lists the structs that can be marshaled.
    StructMarshalling,

    // It lists the arrays of values that Array.CreateInstance can make, or what their elements are.
    ValueArrays,

    // It lists the shared arrays of references.
    SharedArrays,

    // It lists the Nullable<T> types.
    NullableTypes,

    // It lists the types of array elements that Array.GetValue treats in a way of their own.
    ArrayElements,

    // It lists the types of delegates.
    DelegateTypes,

    // It lists the enums.
    EnumTypes,

    // It puts a value of an enum that it names into text.
    NamedEnumText,

    // It reads the table of any enum it is given. The enums it lists are EnumTypes.
    EnumTables,
}
