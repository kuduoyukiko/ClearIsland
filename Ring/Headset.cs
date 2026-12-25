using System;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// BlackShark V2 Pro 2020 only. Receiver exchange documented in OpenRazer issue 1280.
// Fresh response and charging behavior: HeyOkay/HaloBattery providers/blackshark2020.py.
public static class Headset {
    static readonly byte[] Fresh = {255,15,5,254,18,4,31,8,5};
    public static int Read(string path) {
        if(path.IndexOf("vid_1532&pid_0528", StringComparison.OrdinalIgnoreCase)<0) return -1;
        using(var handle = CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
            IntPtr data;
            if(handle.IsInvalid || !HidD_GetPreparsedData(handle,out data)) return -1;
            var caps=new short[32];
            try { if(HidP_GetCaps(data,caps)!=0x110000 || caps[0]!=1 ||
                     (ushort)caps[1]!=0xff00 || caps[4]!=64) return -1; }
            finally { HidD_FreePreparsedData(data); }
            var request=new byte[64];
            new byte[]{255,10,0,253,4,18,241,2,5}.CopyTo(request,0);
            if(!HidD_SetFeature(handle,request,64)) return -1;
            for(int attempt=0;attempt<4;attempt++) {
                Thread.Sleep(100);
                var reply=new byte[64]; reply[0]=255;
                if(!HidD_GetFeature(handle,reply,64)) return -1;
                int level=Parse(reply);
                if(level>=0) return level;
            }
            return -1;
        }
    }
    internal static int Parse(byte[] reply) {
        if(reply.Length!=64) return -1;
        for(int i=0;i<Fresh.Length;i++) if(reply[i]!=Fresh[i]) return -1;
        if((reply[12]|reply[13])==0 || reply[11]==9 || reply[14]>100) return -1;
        return reply[14];
    }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sa,uint disposition,uint flags,IntPtr template);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr p);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p,[Out] short[] caps);
    [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h,byte[] data,int length);
    [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h,[In,Out] byte[] data,int length);
}
