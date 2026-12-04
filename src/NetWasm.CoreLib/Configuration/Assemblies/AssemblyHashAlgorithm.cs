// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Configuration/Assemblies/AssemblyHashAlgorithm.cs

namespace System.Configuration.Assemblies
{
    public enum AssemblyHashAlgorithm
    {
        None = 0,
        MD5 = 0x8003,
        SHA1 = 0x8004,
        SHA256 = 0x800c,
        SHA384 = 0x800d,
        SHA512 = 0x800e,
    }
}
