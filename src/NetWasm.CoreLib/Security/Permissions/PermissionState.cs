// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Security/Permissions/PermissionState.cs
// NetWasm: unchanged. System.Runtime defines it for PermissionSet's constructor, and System.Security.Permissions'
// net6.0 and later builds name it in their permissions' constructors.

namespace System.Security.Permissions
{
#if SYSTEM_PRIVATE_CORELIB
    [Obsolete(Obsoletions.CodeAccessSecurityMessage, DiagnosticId = Obsoletions.CodeAccessSecurityDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
#endif
    public enum PermissionState
    {
        None = 0,
        Unrestricted = 1,
    }
}
