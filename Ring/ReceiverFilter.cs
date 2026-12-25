using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Linq;
static class ReceiverFilter{
 [DllImport("cfgmgr32.dll",ExactSpelling=true)]static extern int CM_Get_Device_Interface_List_SizeW(out uint count,ref Guid type,IntPtr device,uint flags);
 [DllImport("cfgmgr32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]static extern int CM_Get_Device_Interface_ListW(ref Guid type,IntPtr device,[Out]char[] data,uint count,uint flags);
 // Mirrors the vendor allowlist in backends/multibrand/multibrand_cli.py.
 static readonly HashSet<string> vendors=new HashSet<string>("1532 0B05 1B1C 3434 3554 3710 373B 3770 33E4 373E 5253 3837 A8A5 2023 1E71 36A7 249A 248A 388D 320F 05AC 3151 24AE 1D57 089D 088D 36B0 260D 258A 361D 3057 3367 413C 046D".Split(' '));
 static readonly Regex ids=new Regex(@"VID[_&]([0-9A-F]{4,8})");
 internal static bool Needed(string data){
 if(data==null)return true;
 foreach(string path in data.ToUpperInvariant().Split('\0')){
 foreach(Match m in ids.Matches(path)){
 string value=m.Groups[1].Value;string vid=value.Substring(value.Length-4);
 if(!vendors.Contains(vid))continue;
 if(vid=="1532"&&path.Contains("VID_1532&PID_00B7"))continue;
 return true;}}
 return false;}
 internal static bool Needed(){
 try{var type=new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");uint n;
 if(CM_Get_Device_Interface_List_SizeW(out n,ref type,IntPtr.Zero,0)!=0||n<2||n>4000000)return true;
 var data=new char[n];if(CM_Get_Device_Interface_ListW(ref type,IntPtr.Zero,data,n,0)!=0)return true;
 return Needed(new string(data));}catch{return true;}}
}
