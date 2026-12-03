// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/InteropServices/LayoutKind.cs

namespace System.Runtime.InteropServices
{
    // Used in the StructLayoutAttribute class
    public enum LayoutKind
    {
        Sequential = 0,
        Extended = 1,
        Explicit = 2,
        Auto = 3,
    }
}
