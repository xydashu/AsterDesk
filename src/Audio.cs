using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AsterDesk {
    // Core Audio session controls. No master-device volume or unrelated sessions are modified.
    internal sealed class AudioRow : IDisposable {
        public int Pid; public string Name; public ISimpleAudioVolume Volume; public object Session;
        public float Get() {float v;Marshal.ThrowExceptionForHR(Volume.GetMasterVolume(out v));return v;}
        public bool Muted(){bool m;Marshal.ThrowExceptionForHR(Volume.GetMute(out m));return m;}
        public void Set(float value){Guid source=Guid.Empty;Marshal.ThrowExceptionForHR(Volume.SetMasterVolume(Math.Max(0,Math.Min(1,value)),ref source));}
        public void Mute(bool value){Guid source=Guid.Empty;Marshal.ThrowExceptionForHR(Volume.SetMute(value,ref source));}
        public void Dispose(){ if(Session!=null && Marshal.IsComObject(Session))Marshal.ReleaseComObject(Session); Session=null;Volume=null;}
    }
    internal static class Audio {
        public static List<AudioRow> GetSessions(IEnumerable<int> pids) {
            var allowed=new HashSet<int>(pids);
            var rows=new List<AudioRow>(); if(allowed.Count==0)return rows;
            object deviceEnum=null, device=null, mgrObj=null, sessionEnum=null;
            try {
                deviceEnum=new MMDeviceEnumerator();
                IMMDevice dev; Marshal.ThrowExceptionForHR(((IMMDeviceEnumerator)deviceEnum).GetDefaultAudioEndpoint(0,1,out dev)); device=dev;
                Guid iid=typeof(IAudioSessionManager2).GUID;
                Marshal.ThrowExceptionForHR(dev.Activate(ref iid,23,IntPtr.Zero,out mgrObj));
                IAudioSessionEnumerator sessions;
                Marshal.ThrowExceptionForHR(((IAudioSessionManager2)mgrObj).GetSessionEnumerator(out sessions));sessionEnum=sessions;
                int count;Marshal.ThrowExceptionForHR(sessions.GetCount(out count));
                for(int i=0;i<count;i++){
                    object o=null;bool kept=false;
                    try {
                        Marshal.ThrowExceptionForHR(sessions.GetSession(i,out o));
                        var ctrl=(IAudioSessionControl2)o;uint pid;int result=ctrl.GetProcessId(out pid);
                        // S_OK only: cross-process or ambiguous sessions are excluded.
                        if(result!=0||pid==0||!allowed.Contains((int)pid))continue;
                        int state;if(ctrl.GetState(out state)!=0||state==2)continue;
                        string name;try{using(var p=Process.GetProcessById((int)pid)){name=p.ProcessName;}}catch{continue;}
                        var simple=(ISimpleAudioVolume)o;
                        rows.Add(new AudioRow{Pid=(int)pid,Name=name,Volume=simple,Session=o});kept=true;
                    } finally {if(!kept&&o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
                }
                return rows;
            } catch { foreach(var item in rows)item.Dispose();throw; }
            finally {
                foreach(object o in new[]{sessionEnum,mgrObj,device,deviceEnum})if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);
            }
        }
    }
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class MMDeviceEnumerator {}
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    internal interface IMMDeviceEnumerator {
        [PreserveSig]int EnumAudioEndpoints(int flow,uint states, out IntPtr devices);
        [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IMMDevice device);
        [PreserveSig]int GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IMMDevice device);
        [PreserveSig]int RegisterEndpointNotificationCallback(IntPtr callback);
        [PreserveSig]int UnregisterEndpointNotificationCallback(IntPtr callback);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    internal interface IMMDevice {
        [PreserveSig]int Activate(ref Guid iid,uint clsctx,IntPtr activation,[MarshalAs(UnmanagedType.IUnknown)]out object result);
        [PreserveSig]int OpenPropertyStore(uint mode,out IntPtr store);
        [PreserveSig]int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
        [PreserveSig]int GetState(out uint state);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    internal interface IAudioSessionManager2 {
        [PreserveSig]int GetAudioSessionControl(IntPtr guid,uint flags,out IntPtr session);
        [PreserveSig]int GetSimpleAudioVolume(IntPtr guid,uint flags,out IntPtr volume);
        [PreserveSig]int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
        [PreserveSig]int RegisterSessionNotification(IntPtr notification);
        [PreserveSig]int UnregisterSessionNotification(IntPtr notification);
        [PreserveSig]int RegisterDuckNotification(IntPtr id,IntPtr notification);
        [PreserveSig]int UnregisterDuckNotification(IntPtr notification);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
    internal interface IAudioSessionEnumerator {
        [PreserveSig]int GetCount(out int count);
        [PreserveSig]int GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
    internal interface IAudioSessionControl2 {
        [PreserveSig]int GetState(out int state);
        [PreserveSig]int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)]out string name);
        [PreserveSig]int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)]string name,ref Guid context);
        [PreserveSig]int GetIconPath([MarshalAs(UnmanagedType.LPWStr)]out string path);
        [PreserveSig]int SetIconPath([MarshalAs(UnmanagedType.LPWStr)]string path,ref Guid context);
        [PreserveSig]int GetGroupingParam(out Guid group);
        [PreserveSig]int SetGroupingParam(ref Guid group,ref Guid context);
        [PreserveSig]int RegisterAudioSessionNotification(IntPtr events);
        [PreserveSig]int UnregisterAudioSessionNotification(IntPtr events);
        [PreserveSig]int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
        [PreserveSig]int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
        [PreserveSig]int GetProcessId(out uint pid);
        [PreserveSig]int IsSystemSoundsSession();
        [PreserveSig]int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)]bool optOut);
    }
    [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
    internal interface ISimpleAudioVolume {
        [PreserveSig]int SetMasterVolume(float level,ref Guid context);
        [PreserveSig]int GetMasterVolume(out float level);
        [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
        [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
    }
}
