using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GameShow
{
    internal sealed class GameSession
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Startup { public int cb; public string reserved, desktop, title; public int x,y,cx,cy,charsX,charsY,fill,flags; public short show,reservedSize; public IntPtr reservedPtr,input,output,error; }
        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo { public IntPtr process,thread; public int pid,tid; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Accounting { public long user,kernel,periodUser,periodKernel; public uint faults,total,active,terminated; }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] private static extern IntPtr CreateJobObject(IntPtr attr,string name);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] private static extern bool CreateProcess(string app,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string directory,ref Startup startup,out ProcessInfo process);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool QueryInformationJobObject(IntPtr job,int type,out Accounting info,int size,IntPtr length);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle,uint timeout);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool IsProcessInJob(IntPtr process,IntPtr job,[MarshalAs(UnmanagedType.Bool)] out bool belongs);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);

        internal string Run(ProcessStartInfo spec,TimeSpan timeout)
        {
            return Run(spec,timeout,CancellationToken.None,null);
        }

        internal string Run(ProcessStartInfo spec,TimeSpan timeout,CancellationToken stop,Func<TimeSpan,bool> save,Func<bool> foregroundFixture=null)
        {
            IntPtr job=CreateJobObject(IntPtr.Zero,null);
            if(job==IntPtr.Zero) throw new Win32Exception();
            ProcessInfo process=new ProcessInfo();
            // A stalled observer cannot verify focus across the missed samples.
            var observation=new SessionObservation(save,TimeSpan.FromMilliseconds(200));
            try
            {
                var startup=new Startup(); startup.cb=Marshal.SizeOf(startup);
                if(!CreateProcess(spec.FileName,new StringBuilder("\""+spec.FileName+"\" "+spec.Arguments),IntPtr.Zero,IntPtr.Zero,false,4,IntPtr.Zero,spec.WorkingDirectory,ref startup,out process)) throw new Win32Exception();
                // No kill-on-close flag: timeouts and closing GameShow leave games running.
                bool tracked=AssignProcessToJobObject(job,process.process);
                if(ResumeThread(process.thread)==uint.MaxValue) throw new Win32Exception();
                var watch=Stopwatch.StartNew();
                while(!stop.IsCancellationRequested)
                {
                    TimeSpan sample=watch.Elapsed;
                    if(sample>=timeout)break;
                    bool running;
                    if(tracked)
                    {
                        Accounting info;
                        if(!QueryInformationJobObject(job,1,out info,Marshal.SizeOf(typeof(Accounting)),IntPtr.Zero))
                            return "Seguimiento interrumpido. Solo se conserva el tiempo confirmado.";
                        running=info.active>0;
                        if(running)
                        {
                            bool foreground=save!=null&&(foregroundFixture!=null?foregroundFixture():ForegroundBelongsToJob(job));
                            observation.ConfirmActive(sample,foreground);
                        }
                    }
                    else running=WaitForSingleObject(process.process,0)==258;
                    if(!running) return !tracked ? "Terminó el proceso inicial. Windows no permitió seguir sus hijos ni registrar tiempo." :
                        !observation.Valid ? "Salida temprana: revisa el juego o emulador." : "Sesión finalizada.";
                    Thread.Sleep(50);
                }
                if(stop.IsCancellationRequested)return "Seguimiento cerrado. Se conserva el tiempo confirmado.";
                return "Tiempo de seguimiento agotado. El juego puede seguir abierto; no se terminó ningún proceso.";
            }
            finally
            {
                if(process.thread!=IntPtr.Zero) CloseHandle(process.thread);
                if(process.process!=IntPtr.Zero) CloseHandle(process.process);
                CloseHandle(job);
                observation.Flush();
            }
        }

        private static bool ForegroundBelongsToJob(IntPtr job)
        {
            IntPtr window=GetForegroundWindow();
            uint pid;
            if(window==IntPtr.Zero||GetWindowThreadProcessId(window,out pid)==0||pid==0)return false;
            IntPtr process=OpenProcess(0x1000,false,pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if(process==IntPtr.Zero)return false;
            try
            {
                bool belongs;
                return IsProcessInJob(process,job,out belongs)&&belongs&&GetForegroundWindow()==window;
            }
            finally{CloseHandle(process);}
        }
    }
}
