// GPL-3.0. Read-only Intel digital thermal sensors for the tested i7-11800H.
using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

sealed class Sensor : IDisposable {
 const string ModuleHash="30A5A302283DE1E080DFEE99E686ECA91D7E53E911095CB91A320FB961F1CE12";
 IntPtr handle;
 List<int> cpus;
 public readonly int[] Cores=new int[8];

 const string Lib=@"C:\Program Files\PawnIO\PawnIOLib.dll";
 [DllImport(Lib)] static extern int pawnio_open(out IntPtr h);
 [DllImport(Lib)] static extern int pawnio_close(IntPtr h);
 [DllImport(Lib)] static extern int pawnio_load(IntPtr h,byte[] data,UIntPtr len);
 [DllImport(Lib,CharSet=CharSet.Ansi,ExactSpelling=true)] static extern int pawnio_execute(IntPtr h,string name,ulong[] input,UIntPtr n,[Out] ulong[] output,UIntPtr m,out UIntPtr count);
 [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
 [DllImport("kernel32.dll",SetLastError=true)] static extern UIntPtr SetThreadAffinityMask(IntPtr thread,UIntPtr mask);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetLogicalProcessorInformation(IntPtr buf,ref uint len);
 [DllImport("kernel32.dll")] static extern uint GetCurrentProcessorNumber();
 // On x64 SYSTEM_LOGICAL_PROCESSOR_INFORMATION occupies 32 bytes.
 // Select one logical processor per RelationProcessorCore record.
 static List<int> Map(){
   uint size=0;
   GetLogicalProcessorInformation(IntPtr.Zero,ref size);
   if(IntPtr.Size!=8 || size==0 || size%32!=0)throw new Exception("topology");
   IntPtr p=Marshal.AllocHGlobal((int)size);
   try{
     var a=new List<int>();
     if(!GetLogicalProcessorInformation(p,ref size))throw new Exception("topology");
     for(int off=0;off<size;off+=32){
       if(Marshal.ReadInt32(p,off+8)!=0)continue;
       ulong mask=(ulong)Marshal.ReadInt64(p,off);
       for(int k=0;k<64;k++) if((mask&(1UL<<k))!=0){a.Add(k);break;}
     }
     if(a.Count!=8)throw new Exception("core count");
     return a;
   }finally{Marshal.FreeHGlobal(p);}
 }
 static ulong Read(IntPtr h,ulong id) {
   ulong[] data=new ulong[1];UIntPtr count;
   int hr=pawnio_execute(h,"ioctl_read_msr",new ulong[]{id},(UIntPtr)1,data,(UIntPtr)1,out count);
   if(hr<0 || count.ToUInt64()!=1)throw new Exception("MSR "+id.ToString("X")+" HRESULT "+hr.ToString("X")+" count="+count);
   return data[0];
 }
 static int Core(IntPtr h,int cpu){
    IntPtr th=GetCurrentThread();
    UIntPtr old=SetThreadAffinityMask(th,(UIntPtr)(1UL<<cpu));
    if(old==UIntPtr.Zero)throw new Exception("affinity");
    try{
      if(GetCurrentProcessorNumber()!=cpu)throw new Exception("pin failed");
      int tj=(int)((Read(h,0x1a2)>>16)&255);
      ulong status=Read(h,0x19c);
      return Decode(tj,status);
    }finally{if(SetThreadAffinityMask(th,old)==UIntPtr.Zero)throw new Exception("restore affinity");}
 }
 internal static int Decode(int tj,ulong status){
      if((status&(1UL<<31))==0 || tj!=100)throw new Exception("DTS 有效位或 TjMax 异常");
      int temp=tj-(int)((status>>16)&127);
      if(temp<1)throw new Exception("DTS 温度超出范围");
      return temp;
 }

 void Open(){
    using(var q=new ManagementObjectSearcher("SELECT Name,NumberOfCores FROM Win32_Processor"))
    using(var rows=q.Get()){
      if(rows.Count!=1)throw new Exception("仅支持单颗 CPU");
      foreach(ManagementObject row in rows)
        if(!Convert.ToString(row["Name"]).Contains("i7-11800H ") || Convert.ToInt32(row["NumberOfCores"])!=8)
          throw new Exception("仅支持 8 核 i7-11800H");
    }
    cpus=Map();
    string path=Path.Combine(Path.GetDirectoryName(Lib),"IntelMSR.bin");
    if(!File.Exists(path))throw new Exception("未找到 PawnIO 的 IntelMSR.bin");
    byte[] data=File.ReadAllBytes(path);
    using(var sha=SHA256.Create())
      if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","")!=ModuleHash)
        throw new Exception("IntelMSR.bin 校验失败，请使用 0.2.12 版");
    IntPtr h;
    Marshal.ThrowExceptionForHR(pawnio_open(out h));
    try{
      Marshal.ThrowExceptionForHR(pawnio_load(h,data,(UIntPtr)data.Length));
      handle=h;
    }catch{pawnio_close(h);throw;}
 }
 public int Read(){
    if(handle==IntPtr.Zero)Open();
    int hottest=0;
    for(int i=0;i<cpus.Count;i++){
      Cores[i]=Core(handle,cpus[i]);
      hottest=Math.Max(hottest,Cores[i]);
    }
    return hottest;
 }
 public void Dispose(){
    if(handle!=IntPtr.Zero){pawnio_close(handle);handle=IntPtr.Zero;}
 }
}
