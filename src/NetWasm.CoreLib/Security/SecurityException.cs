// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Security/SecurityException.cs

using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System.Security
{
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
#if NETWASM
    // NetWasm: partial, for the PlatformNotSupported member file.
    public partial class SecurityException : SystemException
#else
    public class SecurityException : SystemException
#endif
    {
        private const string DemandedName = "Demanded";
        private const string GrantedSetName = "GrantedSet";
        private const string RefusedSetName = "RefusedSet";
        private const string DeniedName = "Denied";
        private const string PermitOnlyName = "PermitOnly";
        private const string UrlName = "Url";

        public SecurityException()
            : base(SR.Arg_SecurityException)
        {
            HResult = HResults.COR_E_SECURITY;
        }

        public SecurityException(string? message)
            : base(message ?? SR.Arg_SecurityException)
        {
            HResult = HResults.COR_E_SECURITY;
        }

        public SecurityException(string? message, Exception? inner)
            : base(message ?? SR.Arg_SecurityException, inner)
        {
            HResult = HResults.COR_E_SECURITY;
        }

        public SecurityException(string? message, Type? type)
            : base(message ?? SR.Arg_SecurityException)
        {
            HResult = HResults.COR_E_SECURITY;
            PermissionType = type;
        }

        public SecurityException(string? message, Type? type, string? state)
            : base(message ?? SR.Arg_SecurityException)
        {
            HResult = HResults.COR_E_SECURITY;
            PermissionType = type;
            PermissionState = state;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected SecurityException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("SecurityException formatter deserialization is not available on this NetWasm platform.");
#else
        protected SecurityException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            Demanded = (string?)info.GetValueNoThrow(DemandedName, typeof(string));
            GrantedSet = (string?)info.GetValueNoThrow(GrantedSetName, typeof(string));
            RefusedSet = (string?)info.GetValueNoThrow(RefusedSetName, typeof(string));
            DenySetInstance = (string?)info.GetValueNoThrow(DeniedName, typeof(string));
            PermitOnlySetInstance = (string?)info.GetValueNoThrow(PermitOnlyName, typeof(string));
            Url = (string?)info.GetValueNoThrow(UrlName, typeof(string));
        }
#endif

        public override string ToString() => base.ToString();

#if NETWASM
        // NetWasm: GetObjectData is in PlatformNotSupported/Members.System.Security.SecurityException.cs (it throws).
#else
        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            base.GetObjectData(info, context);
            info.AddValue(DemandedName, Demanded, typeof(string));
            info.AddValue(GrantedSetName, GrantedSet, typeof(string));
            info.AddValue(RefusedSetName, RefusedSet, typeof(string));
            info.AddValue(DeniedName, DenySetInstance, typeof(string));
            info.AddValue(PermitOnlyName, PermitOnlySetInstance, typeof(string));
            info.AddValue(UrlName, Url, typeof(string));
        }
#endif

        public object? Demanded { get; set; }
        public object? DenySetInstance { get; set; }
        public AssemblyName? FailedAssemblyInfo { get; set; }
        public string? GrantedSet { get; set; }
        public MethodInfo? Method { get; set; }
        public string? PermissionState { get; set; }
        public Type? PermissionType { get; set; }
        public object? PermitOnlySetInstance { get; set; }
        public string? RefusedSet { get; set; }
        public string? Url { get; set; }
    }
}
