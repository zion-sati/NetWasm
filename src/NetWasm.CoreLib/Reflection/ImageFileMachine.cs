// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Reflection/ImageFileMachine.cs

namespace System.Reflection
{
    public enum ImageFileMachine
    {
        I386 = 0x014c,
        IA64 = 0x0200,
        AMD64 = 0x8664,
        ARM = 0x01c4,
    }
}
