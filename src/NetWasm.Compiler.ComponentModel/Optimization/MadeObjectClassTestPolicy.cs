// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether a method tests for the class its value is declared as ahead of an interface call that then makes an object, as a
// foreach over a List held as IEnumerable<T> does. The object's code is there twice: as a loop without it for that class,
// and as it was for a class derived from it.
public enum MadeObjectClassTestPolicy
{
    Disabled,
    DeclaredClasses,
}
