// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Tests;

internal static class CompilerTestSupport
{
    // What every program with a JavaScript import also imports: the host holds what a failed import threw or rejected
    // with, and the import's JSException takes it (error_pending_message, error_take), gives back a managed exception
    // that crossed to JavaScript (error_pending_managed), compares and reads its error, releases it, and gives an async
    // or synchronous export's JavaScript error back (value_copy, error_offer_export).
    internal static readonly string[] FailedImportErrorImports =
        ["error_offer_export", "error_pending_managed", "error_pending_message", "error_same", "error_stack", "error_take",
         "value_copy", "value_release"];

    internal static IEnumerable<HostInteropImport> ProgramImports(IEnumerable<HostInteropImport> imports) =>
        imports.Where(import => import.Module != "netwasm.host.v1" || !FailedImportErrorImports.Contains(import.Name));

    internal static CompilerOptions CreateReactorOptions(
        TestAssets assets,
        string assembly,
        string entryType,
        string entryMethod,
        WasmTarget target = WasmTarget.Wasm32) => new(
            assembly,
            [assets.CoreLib],
            entryType,
            entryMethod,
            [new RequestedExport("run", entryType, entryMethod)],
            Target: target,
            WitPath: Path.Combine(
                assets.Root,
                "wit",
                "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0");

    internal static IManagedLayoutCompiler CreateManagedLayoutCompiler(
        IManagedTypeLayoutCompilerFactory types,
        IManagedStaticDataBuilderFactory staticData) =>
        new ManagedLayoutCompiler(types, staticData);

    internal static IWholeProgramAnalyzer CreateAnalyzer(
        MetadataCompilationSnapshot metadata,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IBaseTypeIdentityResolver baseTypeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodBodyReader bodies,
        IMethodInstanceResolver methodInstances,
        IMethodImplementationResolver methodImplementations,
        ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .BuildServiceProvider();
        var intrinsics = new RuntimeIntrinsicRegistry(symbols, metadata.Methods);
        return services.GetRequiredService<IWholeProgramAnalyzerFactory>().Create(
            metadata,
            types,
            fields,
            methods,
            typeFinder,
            typeDefinitions,
            identities,
            baseTypeIdentities,
            implementedInterfaces,
            bodies,
            methodInstances,
            methodImplementations,
            symbols,
            _ => null,
            intrinsics,
            new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver()).Resolve(
                FinalWasmOptimization.Oz),
            PlatformWorldCapabilities.None);
    }

    internal static ManagedLayoutSnapshot CreateLayouts(
        MetadataCompilationSnapshot metadata,
        ITypeRepository types,
        IFieldRepository fields,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IMetadataEntityBaseTypeResolver entityBaseTypes,
        IMetadataIdentityBaseTypeResolver identityBaseTypes,
        ReachableProgram program,
        WasmTarget target = WasmTarget.Wasm32)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(program);
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .BuildServiceProvider();
        return services.GetRequiredService<IManagedLayoutCompiler>()
            .Compile(
                metadata,
                types,
                fields,
                typeFinder,
                typeDefinitions,
                identities,
                entityBaseTypes,
                identityBaseTypes,
                program,
                target);
    }

    internal static IValueLayoutResolver CreateValueLayouts(
        ITypeDefinitionResolver types,
        IFieldRepository fields,
        ManagedLayoutSnapshot layouts) => new ValueLayoutResolver(
        types,
        fields,
        new ExplicitValueLayoutResolver(),
        layouts.Target,
        layouts.TypeLayouts.ValueLayoutState, new FieldLayoutFailureBinder());

    internal static ITypeLayoutProvider CreateTypeLayouts(
        ITypeDefinitionResolver types,
        ManagedLayoutSnapshot layouts) => new TypeLayoutProvider(types, layouts);

    internal static IInstanceFieldLayoutProvider CreateInstanceFields(
        ManagedLayoutSnapshot layouts) => new InstanceFieldLayoutProvider(layouts);

    internal static IStaticFieldLayoutProvider CreateStaticFields(
        ManagedLayoutSnapshot layouts) => new StaticFieldLayoutProvider(layouts);

    internal static IStaticDataLayout CreateStaticData(ManagedLayoutSnapshot layouts) =>
        new StaticDataLayoutProvider(layouts);

    internal static IManagedExceptionObjectProvider CreateExceptionObjects(
        ManagedLayoutSnapshot layouts) => new ManagedExceptionObjectProvider(layouts);

    internal static CompilerOptions Options(
        TestAssets assets,
        ImmutableArray<RequestedExport> exports,
        string entryType = "NetWasm.Fixtures.Application.EntryPoint",
        string entryMethod = "Run") => new(
            assets.Application,
            [assets.Library, assets.CoreLib],
            entryType,
        entryMethod,
        exports);

    // The pages a module's active data segments need. A raw module imports its memory, and data
    // segments are written when it is instantiated, so a host that creates that memory sizes it to
    // hold the static data however large CoreLib's reachable data grows.
    internal static long DataSegmentPages(byte[] module)
    {
        var position = 8;
        long end = 0;
        while (position < module.Length)
        {
            var id = module[position++];
            var size = (int)ReadUnsignedLeb(module, ref position);
            var next = position + size;
            if (id == 11)
            {
                var count = ReadUnsignedLeb(module, ref position);
                for (var segment = 0L; segment < count; segment++)
                {
                    var flags = ReadUnsignedLeb(module, ref position);
                    if (flags == 2) ReadUnsignedLeb(module, ref position);
                    long offset = 0;
                    if (flags != 1)
                    {
                        if (module[position++] is not (0x41 or 0x42))
                            throw new InvalidDataException("a data segment's offset is not a constant");
                        offset = ReadSignedLeb(module, ref position);
                        if (module[position++] != 0x0B) throw new InvalidDataException("a data segment's offset does not end");
                    }
                    var length = ReadUnsignedLeb(module, ref position);
                    position += (int)length;
                    if (flags != 1) end = Math.Max(end, offset + length);
                }
            }
            position = next;
        }
        return Math.Max(1, (end + 65535) / 65536);
    }

    private static long ReadUnsignedLeb(byte[] bytes, ref int position)
    {
        long value = 0;
        for (var shift = 0; ; shift += 7)
        {
            var b = bytes[position++];
            value |= (long)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) return value;
        }
    }

    private static long ReadSignedLeb(byte[] bytes, ref int position)
    {
        long value = 0;
        var shift = 0;
        byte b;
        do
        {
            b = bytes[position++];
            value |= (long)(b & 0x7F) << shift;
            shift += 7;
        }
        while ((b & 0x80) != 0);
        return shift < 64 && (b & 0x40) != 0 ? value | (-1L << shift) : value;
    }

    internal static int ExecuteWithNode(
        byte[] module,
        string directory,
        int input,
        int invocationCount = 1,
        string exportName = "run",
        int? expectedEnvironmentReadsBeforeRun = null,
        WasmTarget target = WasmTarget.Wasm32,
        bool inputIsInt64 = false,
        bool assertStateRegistersOnce = false,
        int? expectedEnvironmentReadsAfterRun = null)
    {
        var path = Path.Combine(directory, "application.wasm");
        File.WriteAllBytes(path, module);
        var inputText = input.ToString(
            System.Globalization.CultureInfo.InvariantCulture) +
            (inputIsInt64 ? "n" : "");
        var invocationCountText = invocationCount.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
        var expectedEnvironmentReadsText = expectedEnvironmentReadsBeforeRun?.ToString(
            System.Globalization.CultureInfo.InvariantCulture) ?? "null";
        var expectedEnvironmentReadsAfterRunText = expectedEnvironmentReadsAfterRun?.ToString(
            System.Globalization.CultureInfo.InvariantCulture) ?? "null";
        var assertStateRegistersOnceText = assertStateRegistersOnce ? "true" : "false";
        var pages = DataSegmentPages(module).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var memoryDescriptorText = target == WasmTarget.Wasm64
            ? $"{{initial:{pages}n,address:'i64'}}"
            : $"{{initial:{pages},maximum:65535}}";
        var zeroAddressText = target == WasmTarget.Wasm64 ? "0n" : "0";
        var typeTablePath = System.Text.Json.JsonSerializer.Serialize(Path.Combine(
            AppContext.BaseDirectory, "Correctness", "runtime-type-table.cjs"));
        var script =
            "const fs=require('node:fs');" +
            $"const {{readRuntimeTypeTable}}=require({typeTablePath});" +
            $"const memory=new WebAssembly.Memory({memoryDescriptorText});" +
            "let heap=16;let initialized=false;let environmentReads=0;let staticRootRegistrations=0;let typeRegistrations=0;" +
            "let lastException=0;" +
            "let terminalExceptionType=0;let terminalExceptionMessage=null;" +
            "let departedExceptionFrame=null;" +
            "let filterSearchFloor=0;let application=null;" +
            "let nextPollable=1,collectionCount=0,runtimeRandomState=0n;const weakHandles=[0];const gcHandles=[null];" +
            "const typeBases=new Map(),typeSizes=new Map(),typeAssignable=new Map(),typeInterfaces=new Set(),valueTypeSizes=new Map(),valueTypePayloadOffsets=new Map(),typeReferences=new Map(),valueTypeReferences=new Map(),arrayElementReferences=new Map();const typeObjects=new Map();" +
            "const exceptionFrames=[];" +
            "const z=()=>0;" +
            "const raw=size=>{const p=heap;heap=(heap+size+3)&~3;" +
            "const pages=Math.ceil(heap/65536);const current=memory.buffer.byteLength/65536;" +
            "if(pages>current)memory.grow(pages-current);return p;};" +
            "const valueEnter=size=>{const p=raw(Math.max(16,size+15));return(p+15)&~15;};" +
            "const valueEnterMapped=(size,words)=>valueEnter(((size+15)&~15)+8*words);" +
            "const valueLeave=p=>{};" +
            "const rootEnter=count=>{const frame=raw(4+count*4);" +
            "const v=new DataView(memory.buffer);v.setInt32(frame,0,true);" +
            "for(let i=0;i<count;i++)v.setInt32(frame+4+i*4,0,true);return frame+4;};" +
            "const rootLeave=slots=>{};" +
            "const componentReallocate=(oldAddress,oldSize,alignment,newSize)=>{" +
            "if(newSize===0)return 0;if(alignment<=0||(alignment&(alignment-1))!==0)" +
            "throw Error('invalid component alignment');" +
            "const p=raw(newSize+alignment-1);const aligned=(p+alignment-1)&~(alignment-1);" +
            "if(oldAddress){const count=Math.min(oldSize,newSize);" +
            "new Uint8Array(memory.buffer,aligned,count).set(" +
            "new Uint8Array(memory.buffer,oldAddress,count));}return aligned;};" +
            // malloc's answers: a size is unsigned (one with the top bit set arrives as a negative i32 or i64), and a
            // request this bump heap cannot hold (its rounding wraps at 2 GiB) returns null.
            "const nativeSizes=new Map();" +
            "const nativeCount=size=>Math.max(1,typeof size==='bigint'?Number(BigInt.asUintN(64,size)):size>>>0);" +
            "const nativeAlloc=size=>{const count=nativeCount(size);if(heap+count>=2**31)return 0;" +
            "const p=raw(count);nativeSizes.set(p,count);return p;};" +
            "const nativeRealloc=(oldAddress,size)=>{const p=nativeAlloc(size);if(!p)return 0;" +
            "if(oldAddress){const count=Math.min(nativeSizes.get(oldAddress)||0,Number(size));" +
            "new Uint8Array(memory.buffer,p,count).set(" +
            "new Uint8Array(memory.buffer,oldAddress,count));nativeSizes.delete(oldAddress);}" +
            "return p;};" +
            "const nativeAlignedAlloc=(size,alignment)=>{" +
            "const a=Number(alignment);if(a<=0||(a&(a-1))!==0)return 0;" +
            "const count=nativeCount(size);if(heap+count+a-1>=2**31)return 0;const rawPointer=raw(count+a-1);" +
            "const p=(rawPointer+a-1)&~(a-1);nativeSizes.set(p,count);return p;};" +
            "const nativeAlignedRealloc=(oldAddress,size,alignment)=>{" +
            "const p=nativeAlignedAlloc(size,alignment);if(!p)return 0;" +
            "if(oldAddress){const count=Math.min(nativeSizes.get(oldAddress)||0,Number(size));" +
            "new Uint8Array(memory.buffer,p,count).set(" +
            "new Uint8Array(memory.buffer,oldAddress,count));nativeSizes.delete(oldAddress);}" +
            "return p;};" +
            "const allocatedSizes=new Map();" +
            "const allocate=(size,type)=>{if(!typeBases.has(type))" +
            "throw Error(`allocation used unregistered type ${type}`);const p=raw(size);" +
            "allocatedSizes.set(p,Number(size));new DataView(memory.buffer).setInt32(p,type,true);return p;};" +
            // A shallow clone copies the allocation's bytes: fields, or an array's or string's
            // inline elements.
            "const objectClone=source=>{const address=Number(source);if(!address)return source;" +
            "const type=new DataView(memory.buffer).getInt32(address,true);" +
            "const size=allocatedSizes.get(address)??typeSizes.get(type);" +
            "if(size===undefined)throw Error('object clone layout is missing');" +
            "const clone=allocate(size,type);new Uint8Array(memory.buffer,clone,size).set(" +
            "new Uint8Array(memory.buffer,address,size));" +
            "return typeof source==='bigint'?BigInt(clone):clone;};" +
            "const allocateString=(value,length,type)=>{" +
            "if(length<0||length>0x7ffffffb)return 0;" +
            "const p=allocate(8+(length+1)*2,type);const v=new DataView(memory.buffer);" +
            "v.setInt32(p+4,length,true);" +
            "for(let i=0;i<length;i++)v.setUint16(p+8+i*2,value,true);v.setUint16(p+8+length*2,0,true);return p;};" +
            "const getTypeObject=(semantic,type)=>{if(typeObjects.has(semantic))" +
            "return typeObjects.get(semantic);const p=allocate(8,type);" +
            "new DataView(memory.buffer).setInt32(p+4,semantic,true);" +
            "typeObjects.set(semantic,p);return p;};" +
            "const boxedValueClone=source=>{const address=Number(source),v=new DataView(memory.buffer);" +
            "const type=v.getInt32(address,true),objectSize=typeSizes.get(type)," +
            "valueSize=valueTypeSizes.get(type),payloadOffset=valueTypePayloadOffsets.get(type);" +
            "if(objectSize===undefined||valueSize===undefined||payloadOffset===undefined)" +
            "throw Error('boxed value layout is missing');const clone=allocate(objectSize,type);" +
            "new Uint8Array(memory.buffer,clone+payloadOffset,valueSize).set(" +
            "new Uint8Array(memory.buffer,address+payloadOffset,valueSize));" +
            "return typeof source==='bigint'?BigInt(clone):clone;};" +
            "const runtimeHelpersEquals=(left,right)=>{if(left===right)return 1;" +
            "if(left===0||left===0n||right===0||right===0n)return 0;" +
            "const leftAddress=Number(left),rightAddress=Number(right),v=new DataView(memory.buffer);" +
            "const leftType=v.getInt32(leftAddress,true),rightType=v.getInt32(rightAddress,true);" +
            "if(leftType!==rightType)return 0;const valueSize=valueTypeSizes.get(leftType)," +
            "payloadOffset=valueTypePayloadOffsets.get(leftType);" +
            "if(valueSize===undefined||payloadOffset===undefined)return 0;" +
            "const leftBytes=new Uint8Array(memory.buffer,leftAddress+payloadOffset,valueSize)," +
            "rightBytes=new Uint8Array(memory.buffer,rightAddress+payloadOffset,valueSize);" +
            "return leftBytes.every((value,index)=>value===rightBytes[index])?1:0;};" +
            "const array=(length,type,elementType,size=4)=>{arrayElementReferences.set(type,!valueTypeSizes.has(elementType)||valueTypeReferences.get(elementType)===true);" +
            "const p=allocate(16+Math.max(4,length*size),type),data=p+16;const v=new DataView(memory.buffer);" +
            "v.setInt32(p+4,length,true);v.setInt32(p+8,data,true);" +
            "v.setInt32(p+12,elementType,true);return p;};" +
            "const rectangularArray=(rank,dims,type,element,size,refs,bounded=false)=>{" +
            "if(rank<=0||rank>32)return 0;arrayElementReferences.set(type,Boolean(refs)||valueTypeReferences.get(element)===true);" +
            "const v=new DataView(memory.buffer),lengths=[];let total=1,stride=1,fail=-1,past=false;" +
            // As the runtime and CoreCLR, first dimension to last; the failure goes into the first length.
            "for(let d=0;d<rank;d++){const n=v.getInt32(dims+d*4,true);lengths[d]=n;" +
            "if(n<0){fail=1;break;}if(n>0x7FFFFFC7)past=true;" +
            "if(bounded&&n>0&&v.getInt32(dims+(rank+d)*4,true)+n-1>0x7FFFFFFF){fail=2;break;}" +
            "total*=n;if(total>0xFFFFFFFF){fail=0;break;}}" +
            "if(fail<0&&past)fail=0;if(fail>=0){v.setInt32(dims,fail,true);return 0;}" +
            // As in the runtime, every shape has room for its lower bounds,
            // which stay zero without bounds; compiled code reads them there.
            "const shape=raw(rank*12),data=total?raw(total*(refs?4:size)):0;" +
            "const result=allocate(24,type),out=new DataView(memory.buffer);" +
            "for(let d=rank-1;d>=0;d--){const n=lengths[d];out.setInt32(shape+d*8,n,true);" +
            "out.setInt32(shape+d*8+4,stride,true);stride*=n;" +
            "if(bounded)out.setInt32(shape+rank*8+d*4,out.getInt32(dims+(rank+d)*4,true),true);}" +
            "out.setInt32(result+4,total,true);out.setInt32(result+8,data,true);" +
            "out.setInt32(result+12,element,true);out.setInt32(result+16,bounded?rank|0x80000000:rank,true);" +
            "out.setInt32(result+20,shape,true);return result;};" +
            "const isTypeAssignable=(type,target)=>{" +
            "while(type){if(type===target||typeAssignable.get(type)?.has(target))return 1;type=typeBases.get(type)||0;}return 0;};" +
            "let sharedArrays=null;const registerSharedArrays=(table,count)=>{const v=new DataView(memory.buffer)," +
            "shapes=[0,1,2,3].map(s=>v.getInt32(table+s*4,true)),targets=new Map();for(let i=0;i<count;i++){" +
            "const at=table+16+i*12;targets.set(v.getInt32(at,true),{shared:v.getInt32(at+4,true),element:v.getInt32(at+8,true)});}" +
            "sharedArrays={shapes,targets};};" +
            "const isSharedArrayType=type=>type!==0&&sharedArrays!==null&&sharedArrays.shapes.includes(type);" +
            "const isAssignable=(object,target)=>{if(!object)return 0;const v=new DataView(memory.buffer),type=v.getInt32(object,true);" +
            "if(isTypeAssignable(type,target))return 1;const entry=isSharedArrayType(type)?sharedArrays.targets.get(target):undefined;" +
            "return entry!==undefined&&entry.shared===type?isTypeAssignable(v.getInt32(object+12,true),entry.element):0;};" +
            "const arrayCopy=(source,sourceIndex,destination,destinationIndex,length)=>{" +
            "const v=new DataView(memory.buffer),sourceElement=v.getInt32(source+12,true)," +
            "destinationElement=v.getInt32(destination+12,true)," +
            "sourceSize=valueTypeSizes.get(sourceElement),destinationSize=valueTypeSizes.get(destinationElement);" +
            "const sourceType=v.getInt32(source,true),destinationType=v.getInt32(destination,true);" +
            "const shared=isSharedArrayType(sourceType)||isSharedArrayType(destinationType)," +
            "left=shared?sourceElement:sourceType,right=shared?destinationElement:destinationType;" +
            "if(!isTypeAssignable(left,right)&&!isTypeAssignable(right,left)&&!typeInterfaces.has(sourceElement)&&!typeInterfaces.has(destinationElement))return 1;" +
            "if((sourceSize!==undefined)!==(destinationSize!==undefined))return 1;" +
            "const sourceData=v.getInt32(source+8,true),destinationData=v.getInt32(destination+8,true);" +
            "if(sourceSize!==undefined){if(sourceSize!==destinationSize)return 1;" +
            "const bytes=length*sourceSize,copy=new Uint8Array(memory.buffer,sourceData+sourceIndex*sourceSize,bytes).slice();" +
            "new Uint8Array(memory.buffer,destinationData+destinationIndex*destinationSize,bytes).set(copy);return 0;}" +
            "const backward=source===destination&&destinationIndex>sourceIndex&&destinationIndex<sourceIndex+length;" +
            "for(let step=0;step<length;step++){const i=backward?length-step-1:step;const value=v.getInt32(sourceData+(sourceIndex+i)*4,true);" +
            "if(value&&!isAssignable(value,destinationElement))return 2;" +
            "v.setInt32(destinationData+(destinationIndex+i)*4,value,true);}return 0;};" +
            "const arrayClear=(array,index,length)=>{const v=new DataView(memory.buffer)," +
            "element=v.getInt32(array+12,true),size=valueTypeSizes.get(element)||4,data=v.getInt32(array+8,true);" +
            "new Uint8Array(memory.buffer,data+index*size,length*size).fill(0);};" +
            "const arrayClone=(source,sourceIndex,requestedLength)=>{const v=new DataView(memory.buffer),type=v.getInt32(source,true)," +
            "sourceLength=v.getInt32(source+4,true),full=requestedLength<0,length=full?sourceLength:requestedLength," +
            "element=v.getInt32(source+12,true);if(sourceIndex<0||length<0||sourceIndex>sourceLength||length>sourceLength-sourceIndex)throw Error('array clone range');" +
            "const size=valueTypeSizes.get(element);let clone;if(typeSizes.get(type)===24){" +
            "if(!full)throw Error('rectangular array range clone');" +
            "const flags=v.getInt32(source+16,true),rank=flags&0x7fffffff,bounded=flags<0," +
            "shape=v.getInt32(source+20,true),dims=raw(rank*(bounded?8:4));" +
            "for(let d=0;d<rank;d++){v.setInt32(dims+d*4,v.getInt32(shape+d*8,true),true);" +
            "if(bounded)v.setInt32(dims+(rank+d)*4,v.getInt32(shape+rank*8+d*4,true),true);}" +
            "clone=rectangularArray(rank,dims,type,element,size||0,size===undefined?1:0,bounded);}" +
            "else clone=array(length,type,element,size||4);" +
            "return arrayCopy(source,sourceIndex,clone,0,length)===0?clone:0;};" +
            "const arrayGetValue=(array,index,underlying,payloadOffset)=>{const v=new DataView(memory.buffer)," +
            "length=v.getInt32(array+4,true);if(index<0||index>=length)throw Error('array index out of range');" +
            "const data=v.getInt32(array+8,true);let element=v.getInt32(array+12,true),size=valueTypeSizes.get(element);" +
            "if(size===undefined)return v.getUint32(data+index*4,true);" +
            "let slot=data+index*size;if(underlying){if(!v.getUint8(slot))return 0;slot+=payloadOffset;element=underlying;size=valueTypeSizes.get(element);}" +
            "const boxed=allocate(typeSizes.get(element),element),payload=valueTypePayloadOffsets.get(element);" +
            "new Uint8Array(memory.buffer,boxed+payload,size).set(new Uint8Array(memory.buffer,slot,size));" +
            "return boxed;};" +
            "const arraySetValue=(array,index,value,underlying,payloadOffset)=>{" +
            "const v=new DataView(memory.buffer),length=v.getInt32(array+4,true);" +
            "if(index<0||index>=length)throw Error('array index out of range');" +
            "const data=v.getInt32(array+8,true),element=v.getInt32(array+12,true),size=valueTypeSizes.get(element);" +
            "if(size===undefined){if(value&&!isAssignable(value,element))return 1;v.setUint32(data+index*4,value,true);return 0;}" +
            "let slot=data+index*size;if(!value){new Uint8Array(memory.buffer,slot,size).fill(0);return 0;}" +
            "const required=underlying||element;if(v.getInt32(value,true)!==required)return 1;" +
            "const copySize=valueTypeSizes.get(required),offset=valueTypePayloadOffsets.get(required);" +
            "if(copySize===undefined||offset===undefined)throw Error('array value layout is missing');" +
            "if(underlying){if(!payloadOffset||payloadOffset>size||copySize>size-payloadOffset)throw Error('nullable layout');" +
            "new Uint8Array(memory.buffer,slot,size).fill(0);v.setUint8(slot,1);slot+=payloadOffset;}" +
            "new Uint8Array(memory.buffer,slot,copySize).set(new Uint8Array(memory.buffer,value+offset,copySize));return 0;};" +
            "const beginThrow=exception=>{lastException=exception;" +
            "const v=new DataView(memory.buffer);" +
            "for(let frame=exceptionFrames.length;frame>filterSearchFloor;frame--){" +
            "const f=exceptionFrames[frame-1];f.targetClause=0;const raw=f.count>>>0;" +
            "const filtered=(raw>>>31)!==0;const count=raw&0x7fffffff;" +
            "for(let clause=0;clause<count;clause++){let accepted=0;" +
            "if(filtered){const entry=f.metadata+clause*12;const kind=v.getInt32(entry,true);" +
            "if(kind===0)accepted=isAssignable(exception,v.getInt32(entry+4,true));" +
            "else{const saved=[lastException,filterSearchFloor];" +
            "filterSearchFloor=frame;accepted=application.exports['netwasm.filter'](" +
            "v.getInt32(entry+4,true),exception,f.environment);" +
            "[lastException,filterSearchFloor]=saved;}}" +
            "else accepted=isAssignable(exception,v.getInt32(f.metadata+clause*4,true));" +
            "if(accepted){f.targetClause=clause+1;return;}}}};" +
            "const runtime={memory,initialize:staticEnd=>{" +
            "if(initialized)return 0;heap=(Number(staticEnd)+3)&~3;initialized=true;return 1;},is_initialized:()=>initialized?1:0,allocate," +
            "allocate_finalizable:allocate,allocate_object:allocate," +
            // No runs: address zero holds an exhausted run (the first KiB is unused).
            $"allocation_run:()=>{zeroAddressText},allocation_slot:size=>size,allocation_runs_enabled:z," +
            "allocate_object_fallback:allocate," +
            $"allocate_string_from_run:()=>{zeroAddressText},allocate_string_fallback:(length,type)=>allocateString(0,length,type)," +
            "initialize_finalization:z,finalizers_waiting:z," +
            "component_realloc:componentReallocate,component_free:z," +
            "native_alloc:nativeAlloc,native_realloc:nativeRealloc,native_free:p=>nativeSizes.delete(p)," +
            "native_aligned_alloc:nativeAlignedAlloc,native_aligned_realloc:nativeAlignedRealloc," +
            "native_aligned_free:p=>nativeSizes.delete(p)," +
            "register_types:table=>{typeRegistrations++;for(const e of readRuntimeTypeTable(new Uint8Array(memory.buffer),Number(table))){" +
            "typeBases.set(e.type,e.base);typeSizes.set(e.type,e.size);typeAssignable.set(e.type,e.assignable);" +
            "if(e.isInterface)typeInterfaces.add(e.type);typeReferences.set(e.type,e.references);" +
            "if(e.value){valueTypeSizes.set(e.type,e.value.size);valueTypePayloadOffsets.set(e.type,e.value.payload);valueTypeReferences.set(e.type,e.value.references);}}}," +
            "type_base_id:type=>typeBases.get(type)||0,type_is_assignable:isTypeAssignable," +
            "register_static_roots:()=>{staticRootRegistrations++;},root_frame_enter:rootEnter,root_frame_leave:rootLeave," +
            "value_frame_enter:valueEnter,value_frame_enter_mapped:valueEnterMapped,value_frame_leave:valueLeave," +
            "value_frame_leave_mapped:valueLeave," +
            "handle_new:()=>0,handle_get:()=>0,handle_release:z," +
            "begin_throw:beginThrow,begin_rethrow:beginThrow," +
            "allocate_reference_array:array,allocate_value_array:array,allocate_uninitialized_value_array:array," +
            "allocate_rectangular_array:rectangularArray," +
            "allocate_bounded_rectangular_array:(...args)=>rectangularArray(...args,true)," +
            "array_rank:array=>typeSizes.get(new DataView(memory.buffer).getInt32(array,true))===24" +
            "?(new DataView(memory.buffer).getInt32(array+16,true)&0x7fffffff):1," +
            "array_get_length:(array,dimension)=>{const v=new DataView(memory.buffer)," +
            "rect=typeSizes.get(v.getInt32(array,true))===24;if(!rect)return dimension===0" +
            "?v.getInt32(array+4,true):-1;const rank=v.getInt32(array+16,true)&0x7fffffff;" +
            "return dimension<0||dimension>=rank?-1:" +
            "v.getInt32(v.getInt32(array+20,true)+dimension*8,true);}," +
            "array_get_lower_bound:(array,dimension)=>{const v=new DataView(memory.buffer);" +
            "if(typeSizes.get(v.getInt32(array,true))!==24)return 0;const flags=v.getInt32(array+16,true);" +
            "return flags>=0?0:v.getInt32(v.getInt32(array+20,true)+(flags&0x7fffffff)*8+dimension*4,true);}," +
            "array_get_value:arrayGetValue,array_set_value:arraySetValue,array_set_value_shared:arraySetValue," +
            "array_copy:arrayCopy,array_copy_shared:arrayCopy,array_clear:arrayClear,array_clone:arrayClone," +
            "allocate_string:allocateString,get_type_object:getTypeObject," +
            "register_type_objects:(first,count,stride)=>{const v=new DataView(memory.buffer);" +
            "for(let i=0;i<count;i++){const p=first+i*stride;typeObjects.set(v.getInt32(p+4,true),p);}}," +
            $"type_object_cache_address:()=>{zeroAddressText}," +
            "suppress_finalize:z,weak_handle_new:(target,trackResurrection)=>{weakHandles.push(target);return weakHandles.length-1;},weak_handle_get:handle=>weakHandles[handle]??0,weak_handle_set:(handle,target)=>{weakHandles[handle]=target;},weak_handle_release:handle=>{weakHandles[handle]=0;},gc_handle_new:(target,kind)=>{gcHandles.push({target,kind});return((gcHandles.length-1)<<2)|kind;},gc_handle_get:handle=>gcHandles[handle>>2]?.target??0,gc_handle_set:(handle,target)=>{const entry=gcHandles[handle>>2];if(entry)entry.target=target;},gc_handle_release:handle=>{gcHandles[handle>>2]=null;},gc_handle_address:handle=>gcHandles[handle>>2]?.target??0,object_contains_references:o=>{const t=new DataView(memory.buffer).getInt32(Number(o),true);return(arrayElementReferences.get(t)??typeReferences.get(t)===true)?1:0;},reregister_for_finalize:z," +
            "gc_get_metric:metric=>metric===0?BigInt(collectionCount):metric===3?1n:0n," +
            "gc_metric_is_supported:metric=>metric!==4," +
            "gc_wait_for_pending_finalizers:()=>{}," +
            "object_identity_hash:value=>value|0," +
            "object_clone:objectClone,boxed_value_clone:boxedValueClone," +
            "runtime_helpers_equals:runtimeHelpersEquals," +
            "random_seed:()=>runtimeRandomState=BigInt.asUintN(64,runtimeRandomState+0x9e3779b97f4a7c15n)," +
            "report_unobserved_task_exception:z,report_unhandled_exception:()=>process.stderr.write('unhandled exception hint\\n')," +
            "report_dispatch_miss:()=>process.stderr.write('dispatch miss report\\n')," +
            "is_assignable:isAssignable,is_assignable_shared:isAssignable,register_shared_arrays:registerSharedArrays," +
            "end_catch:()=>{lastException=0;}," +
            "exception_frame_enter:(metadata,count)=>{" +
            "exceptionFrames.push({metadata,count,environment:0,targetClause:0});return exceptionFrames.length;}," +
            "exception_frame_set_environment:(token,environment)=>{" +
            "exceptionFrames[token-1].environment=environment;}," +
            "exception_frame_leave:token=>{if(token!==exceptionFrames.length)throw Error('EH frame');" +
            "departedExceptionFrame=exceptionFrames.pop();}," +
            "exception_frame_unwind:token=>{if(token!==exceptionFrames.length)throw Error('EH frame');" +
            "departedExceptionFrame=exceptionFrames.pop();}," +
            "exception_frame_target_clause:token=>{if(token!==exceptionFrames.length+1)throw Error('EH query');return departedExceptionFrame.targetClause;}," +
            "exception_filter_frames_live:()=>exceptionFrames.some(f=>((f.count>>>0)>>>31)!==0)?1:0," +
            "exception_catch_select:(e,m,count)=>{const v=new DataView(memory.buffer);" +
            "for(let c=0;c<count;c++)if(isAssignable(e,v.getInt32(Number(m)+c*4,true)))return c+1;return 0;}," +
            $"frame_mark_root:()=>{zeroAddressText},frame_mark_value_cursor:()=>{zeroAddressText}," +
            "frame_mark_stack_trace:z,frame_marks_rewind:()=>{},frames_unwind:()=>{}," +
            "exception_cell_enter:e=>{const c=rootEnter(1);new DataView(memory.buffer).setUint32(c,e,true);return c;}," +
            "exception_cell_leave:z," +
            "finalizer_safepoint:z,collect:()=>{collectionCount++;}};" +
            "const wasiSystemClock={now:result=>{const view=new DataView(memory.buffer);" +
            "view.setBigUint64(result,0n,true);view.setUint32(result+8,123000000,true);}};" +
            "let monotonicNow=0n;const wasiMonotonicClock={now:()=>monotonicNow+=1000n};" +
            // WASI 0.3 delays are async-lowered wait-for subtasks; here they return at once.
            "const wasiMonotonicBuiltIns={'[async-lower]wait-for':()=>2};" +
            "let nextWaitableSet=1;const componentBuiltIns={'[waitable-set-new]':()=>nextWaitableSet++," +
            "'[waitable-join]':z,'[waitable-set-wait]':()=>{throw Error('no waitable has an event');}," +
            "'[subtask-drop]':z,'[subtask-cancel]':()=>4};" +
            "let randomByte=0;const wasiRandom={'get-random-bytes':(length,result)=>{" +
            "const count=Number(length),address=componentReallocate(0,0,1,count);" +
            "const bytes=new Uint8Array(memory.buffer,address,count);" +
            "for(let i=0;i<count;i++)bytes[i]=(++randomByte)&255;" +
            "const view=new DataView(memory.buffer),wide=typeof result==='bigint',base=Number(result);" +
            "if(wide){view.setBigUint64(base,BigInt(address),true);" +
            "view.setBigUint64(base+8,BigInt(count),true);}" +
            "else{view.setUint32(base,address,true);view.setUint32(base+4,count,true);}}};" +
            // A process exit ends the run, and its exit code is the program's result.
            "class ProcessExit{constructor(code){this.code=code;}}" +
            "const wasiExit={exit:isError=>{throw new ProcessExit(isError?1:0);}," +
            "'exit-with-code':code=>{throw new ProcessExit(code);}};" +
            "const wasiEnvironment={'get-environment':result=>{" +
            "environmentReads++;" +
            "const view=new DataView(memory.buffer);view.setUint32(result,0,true);" +
            "view.setUint32(result+4,0,true);}};" +
            "const unusedWasiFilesystem=new Proxy({}, {get:()=>z});" +
            "const host=new Proxy({write_i32:z,raise_terminal_exception:z," +
            "report_terminal_exception_v2:(typeId,messageReference,messageLength)=>{" +
            "let message=null;if(messageReference!==0&&messageReference!==0n){" +
            "const characters=new Uint16Array(memory.buffer,Number(messageReference)+8," +
            "Number(messageLength));message=String.fromCharCode(...characters);}" +
            "terminalExceptionType=typeId;terminalExceptionMessage=message;}}," +
            "{get:(target,name)=>target[name]||z});" +
            "WebAssembly.instantiate(fs.readFileSync(process.argv[1]),{" +
            "'netwasm.runtime.v1':runtime,'netwasm.host.v1':host," +
            "'cm32p2|wasi:clocks/system-clock@0.3':wasiSystemClock," +
            "'cm32p2|wasi:clocks/monotonic-clock@0.3':wasiMonotonicClock," +
            "'wasi:clocks/monotonic-clock@0.3.2':wasiMonotonicBuiltIns," +
            "'$root':componentBuiltIns," +
            "'cm32p2|wasi:random/random@0.3':wasiRandom," +
            "'cm64p2|wasi:random/random@0.3':wasiRandom," +
            "'cm32p2|wasi:cli/environment@0.3':wasiEnvironment," +
            "'cm32p2|wasi:cli/exit@0.3':wasiExit," +
            "'cm32p2|wasi:filesystem/preopens@0.3':unusedWasiFilesystem," +
            "'cm32p2|wasi:filesystem/types@0.3':unusedWasiFilesystem," +
            "'wasi:filesystem/types@0.3.2':unusedWasiFilesystem})" +
            ".then(x=>{application=x.instance;" +
            "x.instance.exports.cm32p2_startup_snapshot?.();" +
            "const initialize=x.instance.exports.cm32p2_initialize;" +
            "if(typeof initialize==='function')initialize();" +
            "const expectedEnvironmentReads=" + expectedEnvironmentReadsText + ";" +
            "if(expectedEnvironmentReads!==null&&environmentReads!==expectedEnvironmentReads)" +
            "throw Error(`expected ${expectedEnvironmentReads} environment reads before run, got ${environmentReads}`);" +
            "let result=0;for(let i=0;i<" + invocationCountText + ";i++){" +
            "result=x.instance.exports[" + System.Text.Json.JsonSerializer.Serialize(exportName) + "](" +
            inputText + ");}" +
            "const expectedEnvironmentReadsAfterRun=" + expectedEnvironmentReadsAfterRunText + ";" +
            "if(expectedEnvironmentReadsAfterRun!==null&&environmentReads!==expectedEnvironmentReadsAfterRun)" +
            "throw Error(`expected ${expectedEnvironmentReadsAfterRun} environment reads after run, got ${environmentReads}`);" +
            "if(" + assertStateRegistersOnceText + "&&(typeRegistrations!==1||staticRootRegistrations!==1))" +
            "throw Error(`types were registered ${typeRegistrations} times and static roots ${staticRootRegistrations}`);" +
            "process.stdout.write(String(result));})" +
            ".catch(e=>{if(e instanceof ProcessExit){process.stdout.write(String(e.code));return;}" +
            "const type=lastException?new DataView(memory.buffer).getInt32(lastException,true):0;" +
            "const terminalWasmTrap=e instanceof WebAssembly.RuntimeError;" +
            "process.stderr.write(`terminal exception type=${terminalExceptionType} message=${terminalExceptionMessage}\\nterminal wasm trap=${terminalWasmTrap}\\nmanaged exception pointer=${lastException} type=${type}\\n${e.stack}\\n`);" +
            "process.exitCode=1;});";
        var start = new ProcessStartInfo("node")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(script);
        start.ArgumentList.Add(path);
        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException("failed to start Node.js");
        var outputRead = process.StandardOutput.ReadToEndAsync();
        var errorRead = process.StandardError.ReadToEndAsync();
        ProcessExits.Wait(process, $"node running {path} with input {inputText} ({target})");
        var output = outputRead.GetAwaiter().GetResult();
        var error = errorRead.GetAwaiter().GetResult();
        Assert.True(process.ExitCode == 0, error);
        return int.Parse(output, System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static int ExecuteWithStandardWasiNode(
        byte[] module,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd,
        bool callbackEntry = false,
        string? entryExportName = null,
        bool inputArgument = false) =>
        ExecuteWithStandardWasiNode(
            module,
            directory,
            input,
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            null,
            callbackEntry,
            entryExportName,
            inputArgument: inputArgument);

    internal static int ExecuteWithStandardWasiNode(
        byte[] module,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd,
        IReadOnlyDictionary<string, string> environment,
        string? timeZoneAssetPath,
        byte[]? methodSymbols = null,
        bool callbackEntry = false,
        string? entryExportName = null,
        int expectedEnvironmentReads = 1,
        int expectedPreopenReads = 1,
        int entryInvocationCount = 1,
        bool inputArgument = false,
        byte[]? typeSymbols = null) =>
        ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            input.ToString(System.Globalization.CultureInfo.InvariantCulture),
            target,
            staticDataEnd,
            environment,
            timeZoneAssetPath,
            methodSymbols,
            callbackEntry,
            entryExportName,
            expectedEnvironmentReads,
            expectedPreopenReads,
            entryInvocationCount,
            inputArgument,
            typeSymbols).GetProperty("value").GetInt32();

    internal static long ExecuteWithStandardWasiNode(
        byte[] module,
        string directory,
        long input,
        WasmTarget target,
        int staticDataEnd,
        string entryExportName)
    {
        var inputPath = Path.Combine(directory, $"wasi-input-i64-{target}.json");
        File.WriteAllText(inputPath, System.Text.Json.JsonSerializer.Serialize(new[]
        {
            new { i64 = input.ToString(System.Globalization.CultureInfo.InvariantCulture) },
        }));
        var observation = ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            "@" + inputPath,
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            entryExportName: entryExportName);
        var value = observation.GetProperty("value");
        var descriptor = Assert.Single(value.EnumerateObject());
        Assert.Equal("i64", descriptor.Name);
        Assert.Equal(System.Text.Json.JsonValueKind.String, descriptor.Value.ValueKind);
        return long.Parse(descriptor.Value.GetString()!,
            System.Globalization.CultureInfo.InvariantCulture);
    }

    // Runs a program code splitting cut (docs/code-splitting.md): the oracle links the pieces into the main module
    // before the entry runs, or, when piecesLinked is false, links none, for main-module code that needs no piece.
    internal static int ExecuteSplitWithStandardWasiNode(
        byte[] module,
        IReadOnlyList<byte[]> pieces,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd,
        bool piecesLinked = true) =>
        ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            input.ToString(System.Globalization.CultureInfo.InvariantCulture),
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            splitPieces: pieces,
            splitPiecesLinked: piecesLinked).GetProperty("value").GetInt32();

    // Runs a hot-reload build's entry, then gives the running instance each patch in turn and runs the entry again.
    // Returns every run's value.
    internal static int[] ExecutePatchedWithStandardWasiNode(
        byte[] module,
        IReadOnlyList<byte[]> patches,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd,
        byte[]? methodSymbols = null) =>
        [.. ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            input.ToString(System.Globalization.CultureInfo.InvariantCulture),
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            methodSymbols,
            hotReloadPatches: patches).GetProperty("value").GetString()!.Split(',')
            .Select(value => int.Parse(value, System.Globalization.CultureInfo.InvariantCulture))];

    // Runs a program code splitting cut with no piece linked, where a stand-in's piece is never loaded: the host names
    // the piece and the program stops with a trap, which no catch or finally sees. Returns the host's standard error.
    internal static string ExecuteSplitWithStandardWasiNodeExpectingStop(
        byte[] module,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd,
        IReadOnlyList<string> pieceNames)
    {
        var standardError = string.Empty;
        ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            input.ToString(System.Globalization.CultureInfo.InvariantCulture),
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            splitPieces: [],
            splitPiecesLinked: false,
            splitPieceNames: pieceNames,
            expectedKind: "trap",
            standardError: error => standardError = error);
        return standardError;
    }

    // Runs a program that stops with a trap, which no catch or finally sees. Returns the host's standard error, where the
    // host's stand-ins for the runtime's reports write.
    internal static string ExecuteWithStandardWasiNodeExpectingStop(
        byte[] module,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd)
    {
        var standardError = string.Empty;
        ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            input.ToString(System.Globalization.CultureInfo.InvariantCulture),
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            expectedKind: "trap",
            standardError: error => standardError = error);
        return standardError;
    }

    // The program's standard output as the standard WASI host captured it.
    internal static string ExecuteWithStandardWasiNodeCapturingOutput(
        byte[] module,
        string directory,
        int input,
        WasmTarget target,
        int staticDataEnd,
        byte[]? typeSymbols = null,
        byte[]? methodSymbols = null,
        string? entryExportName = null) =>
        ExecuteWithStandardWasiNodeCore(
            module,
            directory,
            input.ToString(System.Globalization.CultureInfo.InvariantCulture),
            target,
            staticDataEnd,
            ImmutableDictionary<string, string>.Empty,
            null,
            methodSymbols,
            entryExportName: entryExportName,
            typeSymbols: typeSymbols).GetProperty("stdout").GetString()!;

    private static System.Text.Json.JsonElement ExecuteWithStandardWasiNodeCore(
        byte[] module,
        string directory,
        string inputText,
        WasmTarget target,
        int staticDataEnd,
        IReadOnlyDictionary<string, string> environment,
        string? timeZoneAssetPath,
        byte[]? methodSymbols = null,
        bool callbackEntry = false,
        string? entryExportName = null,
        int expectedEnvironmentReads = 1,
        int expectedPreopenReads = 1,
        int entryInvocationCount = 1,
        bool inputArgument = false,
        byte[]? typeSymbols = null,
        bool hostRegistersMethodSymbols = true,
        IReadOnlyList<byte[]>? splitPieces = null,
        bool splitPiecesLinked = true,
        IReadOnlyList<string>? splitPieceNames = null,
        string expectedKind = "value",
        Action<string>? standardError = null,
        IReadOnlyList<byte[]>? hotReloadPatches = null)
    {
        var modulePath = Path.Combine(directory, $"application-{target}.wasm");
        var configurationPath = Path.Combine(directory, $"wasi-host-{target}.json");
        string? Sidecar(byte[]? bytes, string suffix)
        {
            if (bytes is null)
                return null;
            var path = Path.Combine(directory, $"application-{target}.wasm{suffix}");
            File.WriteAllBytes(path, bytes);
            return path;
        }
        var methodSymbolsPath = Sidecar(methodSymbols, ".method-symbols");
        var typeSymbolsPath = Sidecar(typeSymbols, ".type-symbols");
        File.WriteAllBytes(modulePath, module);
        var splitPiecePaths = splitPieces?.Select((bytes, number) =>
        {
            var path = Path.Combine(directory, $"application-{target}.piece{number}.wasm");
            File.WriteAllBytes(path, bytes);
            return path;
        }).ToArray();
        var patchPaths = hotReloadPatches?.Select((bytes, number) =>
        {
            var path = Path.Combine(directory, $"application-{target}.patch{number}.wasm");
            File.WriteAllBytes(path, bytes);
            return path;
        }).ToArray();
        File.WriteAllText(configurationPath, System.Text.Json.JsonSerializer.Serialize(new
        {
            hotReloadPatches = patchPaths,
            splitPieces = splitPiecePaths,
            splitPiecesLinked,
            splitPieceNames,
            environment,
            timeZoneAssetPath,
            methodSymbolsPath,
            typeSymbolsPath,
            hostRegistersMethodSymbols,
            callbackEntry,
            entryExportName,
            entryInvocationCount,
            inputArgument,
        }));
        var oraclePath = Path.Combine(
            AppContext.BaseDirectory,
            "Correctness",
            "netwasm-oracle.mjs");
        var start = new ProcessStartInfo("node")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.ArgumentList.Add(oraclePath);
        start.ArgumentList.Add(modulePath);
        start.ArgumentList.Add(inputText);
        start.ArgumentList.Add(target == WasmTarget.Wasm64 ? "wasm64" : "wasm32");
        start.ArgumentList.Add(staticDataEnd.ToString(
            System.Globalization.CultureInfo.InvariantCulture));
        start.ArgumentList.Add(configurationPath);
        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException("failed to start Node.js");
        var outputRead = process.StandardOutput.ReadToEndAsync();
        var errorRead = process.StandardError.ReadToEndAsync();
        ProcessExits.Wait(process, $"node running {modulePath} with input {inputText} ({target})");
        var output = outputRead.GetAwaiter().GetResult();
        var error = errorRead.GetAwaiter().GetResult();
        Assert.True(process.ExitCode == 0, error);
        standardError?.Invoke(error);
        using var observation = System.Text.Json.JsonDocument.Parse(output);
        var batched = inputText.StartsWith('@');
        Assert.Equal(
            batched ? System.Text.Json.JsonValueKind.Array : System.Text.Json.JsonValueKind.Object,
            observation.RootElement.ValueKind);
        var root = batched
            ? Assert.Single(observation.RootElement.EnumerateArray())
            : observation.RootElement;
        Assert.True(
            root.GetProperty("kind").GetString() == expectedKind,
            root.TryGetProperty("message", out var message)
                ? message.GetString()
                : output);
        if (environment.Count != 0)
        {
            Assert.Equal(expectedEnvironmentReads, root.GetProperty("wasiEnvironmentReads").GetInt32());
            Assert.True(
                root.GetProperty("wasiPreopenReads").GetInt32() == expectedPreopenReads,
                output);
        }
        return root.Clone();
    }

    internal static void ValidateWithNode(byte[] module, string directory)
    {
        var path = Path.Combine(directory, "validation.wasm");
        File.WriteAllBytes(path, module);
        var start = new ProcessStartInfo("node")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.ArgumentList.Add("-e");
        start.ArgumentList.Add(
            "const fs=require('node:fs');new WebAssembly.Module(fs.readFileSync(process.argv[1]));");
        start.ArgumentList.Add(path);
        using var process = Process.Start(start)
                            ?? throw new InvalidOperationException("failed to start Node.js");
        var outputRead = process.StandardOutput.ReadToEndAsync();
        var errorRead = process.StandardError.ReadToEndAsync();
        ProcessExits.Wait(process, $"node validating {path}");
        var output = outputRead.GetAwaiter().GetResult();
        var error = errorRead.GetAwaiter().GetResult();
        Assert.True(process.ExitCode == 0, $"{output}{error}");
    }
}
